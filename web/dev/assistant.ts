import type { IncomingMessage } from 'node:http';
import { loadEnv, type Plugin } from 'vite';

/**
 * Runs the serverless functions inside `npm run dev`, at the addresses they have on Netlify, so the web builder and the
 * game can be tried on one computer. The LLM_* and CLASS_* variables come from the environment or from web/.env. The
 * class records are kept in memory: they go when the server stops.
 */
export function assistantInDev(): Plugin {
  return {
    name: 'assistant-in-dev',
    apply: 'serve',
    configureServer(server) {
      const variables = loadEnv(server.config.mode, server.config.root, ['LLM_', 'CLASS_']);
      for (const [key, value] of Object.entries(variables)) process.env[key] ??= value;
      for (const name of ['assistant', 'class', 'join', 'survey']) {
        server.middlewares.use('/api/' + name, async (req, res) => {
          const { keepInMemory } = await server.ssrLoadModule('/netlify/functions/lib/store.ts');
          keepInMemory();
          const { default: run } = await server.ssrLoadModule(`/netlify/functions/${name}.ts`);
          const answer: Response = await run(await toRequest(req), { ip: req.socket.remoteAddress });
          res.writeHead(answer.status, Object.fromEntries(answer.headers));
          res.end(Buffer.from(await answer.arrayBuffer()));
        });
      }
    },
  };
}

async function toRequest(req: IncomingMessage) {
  const chunks: Buffer[] = [];
  for await (const chunk of req) chunks.push(chunk as Buffer);
  const type = req.headers['content-type'];
  return new Request('http://localhost/api', {
    method: req.method,
    headers: type ? { 'content-type': type } : undefined,
    body: chunks.length ? Buffer.concat(chunks) : undefined,
  });
}
