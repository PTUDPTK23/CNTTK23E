const { test } = require('node:test');
const assert = require('node:assert/strict');
const { grpc, client, grade, createGrader, definition } = require('../src/grpc');
const request = { submission_id: 'test', language: 'PYTHON', source_code: 'print(5)', time_limit_ms: 2000,
  testcases: [{ id: 'tc-1', input: '2 3', expected: '5', weight: 10 }] };
async function service(t, runner) {
  const server = createGrader(runner);
  const port = await new Promise((resolve, reject) => server.bindAsync('127.0.0.1:0', grpc.ServerCredentials.createInsecure(), (error, port) => error ? reject(error) : resolve(port)));
  const c = client(`127.0.0.1:${port}`);
  t.after(() => { c.close(); server.forceShutdown(); });
  return c;
}
test('real HTTP/2 + Protobuf RPC returns accepted and wrong-answer verdicts', async t => {
  const c = await service(t, async (job, tc) => ({ status: 'SUCCESS', output: tc.input === '2 3' ? '5' : 'bad', elapsedMs: 1 }));
  assert.equal((await grade(c, request)).total_score, 10);
  assert.equal((await grade(c, { ...request, testcases: [{ ...request.testcases[0], input: '0 0' }] })).verdict, 'WRONG_ANSWER');
  await assert.rejects(grade(c, { ...request, language: 'UNKNOWN' }), { code: grpc.status.INVALID_ARGUMENT });
  assert.ok(Object.values(definition).some(d => d.format === 'Protocol Buffer 3 DescriptorProto'));
});
test('deadline and cancellation propagate to grading service', async t => {
  let cancelled = false;
  const c = await service(t, (job, tc, signal) => new Promise(resolve => {
    signal.addEventListener('abort', () => { cancelled = true; resolve({ status: 'CANCELLED', output: '', elapsedMs: 1 }); }, { once: true });
  }));
  await assert.rejects(grade(c, request, 100), { code: grpc.status.DEADLINE_EXCEEDED });
  await new Promise(resolve => setTimeout(resolve, 50)); assert.equal(cancelled, true);
  const abort = new AbortController();
  const pending = grade(c, request, 5000, abort.signal); setTimeout(() => abort.abort(), 50);
  await assert.rejects(pending, { code: grpc.status.CANCELLED });
});
test('missing runtime is UNAVAILABLE, never a fake grade', async t => {
  const c = await service(t, async () => { throw new Error('Docker unavailable'); });
  await assert.rejects(grade(c, request), { code: grpc.status.UNAVAILABLE });
});
