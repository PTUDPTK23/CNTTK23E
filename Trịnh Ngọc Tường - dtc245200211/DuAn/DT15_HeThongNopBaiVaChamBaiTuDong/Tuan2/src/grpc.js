const grpc = require('@grpc/grpc-js');
const loader = require('@grpc/proto-loader');
const path = require('node:path');
const definition = loader.loadSync(path.join(__dirname, '../contracts/grading.proto'), {
  keepCase: true, defaults: true, longs: String, enums: String
});
const GradingService = grpc.loadPackageDefinition(definition).dt15.grading.v1.GradingService;
function client(address) { return new GradingService(address, grpc.credentials.createInsecure()); }
function grade(client, job, timeoutMs = 15000, signal) {
  return new Promise((resolve, reject) => {
    let call;
    const cancel = () => call?.cancel();
    if (signal?.aborted) return reject(Object.assign(new Error('Cancelled'), { code: grpc.status.CANCELLED }));
    call = client.gradeSubmission(job, { deadline: new Date(Date.now() + timeoutMs) }, (error, value) => {
      signal?.removeEventListener('abort', cancel);
      error ? reject(error) : resolve(value);
    });
    signal?.addEventListener('abort', cancel, { once: true });
  });
}
function createGrader(run) {
  const server = new grpc.Server({ 'grpc.max_receive_message_length': 128 * 1024 });
  server.addService(GradingService.service, {
    gradeSubmission: async (call, callback) => {
      const req = call.request;
      if (!req.submission_id || !['PYTHON', 'JAVASCRIPT'].includes(req.language) || !req.source_code.trim() || !req.testcases.length || req.testcases.length > 20 || req.time_limit_ms < 100 || req.time_limit_ms > 5000) {
        return callback({ code: grpc.status.INVALID_ARGUMENT, message: 'Invalid grading request' });
      }
      const controller = new AbortController();
      call.on('cancelled', () => controller.abort());
      try {
        const details = [];
        let total = 0;
        for (const tc of req.testcases) {
          if (controller.signal.aborted) return;
          const result = await run(req, tc, controller.signal);
          const passed = result.status === 'SUCCESS' && result.output.trim() === tc.expected.trim();
          if (passed) total += tc.weight;
          details.push({ testcase_id: tc.id, status: passed ? 'PASSED' : result.status === 'SUCCESS' ? 'FAILED' : result.status,
            actual_output: result.output, execution_time_ms: result.elapsedMs });
        }
        const passed = details.filter(d => d.status === 'PASSED').length;
        callback(null, { submission_id: req.submission_id, verdict: passed === details.length ? 'ACCEPTED' : passed ? 'PARTIALLY_ACCEPTED' : 'WRONG_ANSWER', total_score: total, details });
      } catch (error) {
        if (!controller.signal.aborted) callback({ code: grpc.status.UNAVAILABLE, message: 'Grading runtime unavailable' });
      }
    }
  });
  return server;
}
module.exports = { grpc, client, grade, createGrader, definition };
