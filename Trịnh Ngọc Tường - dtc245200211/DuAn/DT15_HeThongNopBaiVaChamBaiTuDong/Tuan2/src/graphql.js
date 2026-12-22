const { buildSchema, parse, validate, execute, getOperationAST } = require('graphql');
const schema = buildSchema(`
  type Assignment { id: ID!, weekNo: Int!, title: String!, description: String!, submissionCount: Int! }
  type Query { assignments: [Assignment!]!, assignment(id: ID!): Assignment }
`);
// Giới hạn tổng số node chặn cả truy vấn sâu và việc nhân rộng bằng alias/fragment.
function nodeCount(node) {
  if (!node || typeof node !== 'object') return 0;
  return 1 + Object.entries(node).filter(([key]) => key !== 'loc')
    .reduce((sum, [, value]) => sum + (Array.isArray(value) ? value.reduce((n, x) => n + nodeCount(x), 0) : nodeCount(value)), 0);
}
function graphqlHandler(store) {
  return async (req, res, next) => {
    const { query, variables, operationName } = req.body;
    if (typeof query !== 'string' || !query.trim() || query.length > 8000 || (variables != null && (typeof variables !== 'object' || Array.isArray(variables)))) {
      return res.status(400).json({ errors: [{ message: 'Invalid GraphQL request' }] });
    }
    let document;
    try { document = parse(query); }
    catch (error) { return res.status(400).json({ errors: [{ message: error.message }] }); }
    const errors = validate(schema, document);
    if (nodeCount(document) > 250) errors.push(new Error('Query exceeds 250 AST nodes'));
    const operation = getOperationAST(document, operationName);
    if (!operation || operation.operation !== 'query') errors.push(new Error('Select one query operation'));
    if (errors.length) return res.status(400).json({ errors: errors.map(e => ({ message: e.message })) });
    // Batching: tất cả resolver cùng dùng 1 lần tải bài tập và 1 GROUP BY.
    let data;
    async function load() {
      if (!data) data = Promise.all([store.assignments(), store.counts(req.user)]).then(([items, counts]) => {
        const byId = new Map(counts.map(c => [c.assignment_id, Number(c.count)]));
        return items.map(a => ({ ...a, weekNo: a.week_no, submissionCount: byId.get(a.id) || 0 }));
      });
      return data;
    }
    try {
      const result = await execute({ schema, document, variableValues: variables, operationName,
        rootValue: { assignments: load, assignment: async ({ id }) => (await load()).find(a => a.id === id) || null } });
      if (result.errors) result.errors = result.errors.map(e => ({ message: e.originalError ? 'Unable to resolve data' : e.message }));
      res.status(result.errors && !result.data ? 400 : 200).json(result);
    } catch (error) { next(error); }
  };
}
module.exports = { graphqlHandler };
