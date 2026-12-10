import http from 'node:http';
import {readFile} from 'node:fs/promises';
const files = {'/':'index.html','/app.js':'app.js','/style.css':'style.css'};
http.createServer(async(req,res)=>{
  const file=files[new URL(req.url,'http://localhost').pathname];
  if(!file){res.writeHead(404);res.end('Not found');return;}
  try { const data=await readFile(new URL(file,import.meta.url));
    res.writeHead(200,{'Content-Type':file.endsWith('.js')?'text/javascript':file.endsWith('.css')?'text/css':'text/html; charset=utf-8','Cache-Control':'no-store','Content-Security-Policy':"default-src 'self'; script-src 'self'; style-src 'self'; connect-src 'none'; base-uri 'none'; frame-ancestors 'none'"});res.end(data);
  } catch {res.writeHead(500);res.end('Cannot read prototype');}
}).listen(4310,'127.0.0.1',()=>console.log('P0 prototype: http://127.0.0.1:4310 (synthetic, memory only)'));
