// H1-03 (client): cấm đi qua JS number cho giá trị tiền/số lượng/tỷ lệ.
// Dùng helper decimal của @erp/design-system (addDecimal, roundDecimal, formatMoney, parseDecimalInput...).
const MONEY_TOKENS = /^(amount|price|total|qty|quantity|rate|money|balance|debit|credit)s?$/;

function tokens(name) {
  return name
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/[_\-$]+/g, ' ')
    .toLowerCase()
    .split(/\s+/)
    .filter(Boolean);
}

export const isMoneyName = (name) => tokens(name).some((t) => MONEY_TOKENS.test(t));

// Lấy tên "gần nhất" của biểu thức: identifier hoặc property cuối (a.b.totalAmount, a?.[x] bỏ qua).
function nameOf(node) {
  if (!node) return null;
  switch (node.type) {
    case 'Identifier': return node.name;
    case 'MemberExpression': return node.computed ? (node.property.type === 'Literal' ? String(node.property.value) : null) : node.property.name;
    case 'ChainExpression': return nameOf(node.expression);
    case 'TSNonNullExpression':
    case 'TSAsExpression':
    case 'TSTypeAssertion':
    case 'TSSatisfiesExpression': return nameOf(node.expression);
    case 'AwaitExpression': return nameOf(node.argument);
    default: return null;
  }
}

const msg = (what) =>
  `${what} trên giá trị tiền/số lượng/tỷ lệ bị cấm (H1-03): dùng decimal string + helper decimal của @erp/design-system.`;

export default {
  meta: {
    type: 'problem',
    schema: [],
    messages: {
      parseFloat: 'parseFloat bị cấm (H1-03): dùng parseDecimalInput/decimal helper của @erp/design-system.',
      number: msg('Number(...)'),
      unaryPlus: msg('Unary +'),
      toFixed: msg('.toFixed'),
    },
  },
  create(context) {
    return {
      CallExpression(node) {
        const c = node.callee;
        if (c.type === 'Identifier' && c.name === 'parseFloat') {
          context.report({ node, messageId: 'parseFloat' });
        } else if (c.type === 'MemberExpression' && !c.computed && c.property.name === 'parseFloat'
          && c.object.type === 'Identifier' && (c.object.name === 'Number' || c.object.name === 'window' || c.object.name === 'globalThis')) {
          context.report({ node, messageId: 'parseFloat' });
        } else if (c.type === 'Identifier' && c.name === 'Number') {
          const n = nameOf(node.arguments[0]);
          if (n && isMoneyName(n)) context.report({ node, messageId: 'number' });
        } else if (c.type === 'MemberExpression' && !c.computed && c.property.name === 'toFixed') {
          const n = nameOf(c.object);
          if (n && isMoneyName(n)) context.report({ node, messageId: 'toFixed' });
        }
      },
      NewExpression(node) {
        if (node.callee.type === 'Identifier' && node.callee.name === 'Number') {
          const n = nameOf(node.arguments[0]);
          if (n && isMoneyName(n)) context.report({ node, messageId: 'number' });
        }
      },
      UnaryExpression(node) {
        if (node.operator !== '+') return;
        const n = nameOf(node.argument);
        if (n && isMoneyName(n)) context.report({ node, messageId: 'unaryPlus' });
      },
    };
  },
};
