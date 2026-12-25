#!/usr/bin/env node
/**
 * ERP MCP Stdio-to-Streamable-HTTP Bridge
 * Cho phép các MCP client chỉ hỗ trợ stdio (Claude Desktop bản cũ, CLI agents) kết nối vào ERP MCP Server (/mcp).
 *
 * Biến môi trường bắt buộc:
 *   ERP_MCP_URL   - URL endpoint /mcp (mặc định: http://127.0.0.1:5000/mcp)
 *   ERP_MCP_TOKEN - Bearer token cấp từ màn hình Nhà phát triển -> MCP Server (erp_mcp_...)
 */
import readline from 'node:readline';

const url = (process.env.ERP_MCP_URL || 'http://127.0.0.1:5000/mcp').trim();
const token = (process.env.ERP_MCP_TOKEN || '').trim();

if (!token) {
  process.stderr.write('[erp-mcp-bridge] ERROR: Thiếu biến môi trường ERP_MCP_TOKEN (erp_mcp_...).\n');
  process.exit(1);
}

const rl = readline.createInterface({ input: process.stdin, crlfDelay: Infinity });

rl.on('line', async (line) => {
  const trimmed = line.trim();
  if (!trimmed) return;
  try {
    const res = await fetch(url, {
      method: 'POST',
      headers: {
        'content-type': 'application/json',
        authorization: `Bearer ${token}`,
      },
      body: trimmed,
    });
    if (res.status === 202) return; // JSON-RPC notification accepted
    const text = await res.text();
    if (text.trim()) {
      process.stdout.write(`${text.trim()}\n`);
    }
  } catch (err) {
    let id = null;
    try {
      id = JSON.parse(trimmed).id ?? null;
    } catch { /* ignore */ }
    const payload = JSON.stringify({
      jsonrpc: '2.0',
      id,
      error: { code: -32000, message: `Bridge connection error: ${err instanceof Error ? err.message : String(err)}` },
    });
    process.stdout.write(`${payload}\n`);
  }
});
