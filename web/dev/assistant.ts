import type { IncomingMessage } from 'node:http';
import { loadEnv, type Plugin } from 'vite';

/**
 * Runs the assistant's serverless function inside `npm run dev`, at the address it has on Netlify, so the web builder
 * and the game can be tried on one computer. The LLM_* variables come from the environment or from web/.env.
 */
export function assistantInDev(): Plugin {
  return {
    name: 'assistant-in-dev',
    apply: 'serve',
    configureServer(server) {
      const variables = loadEnv(server.config.mode, server.config.root, 'LLM_');
      for (const [key, value] of Object.entries(variables)) process.env[key] ??= value;
      server.middlewares.use('/api/assistant', async (req, res) => {
        const { default: assistant } = await server.ssrLoadModule('/netlify/functions/assistant.ts');
        const answer: Response = await assistant(await toRequest(req), { ip: req.socket.remoteAddress });
        res.writeHead(answer.status, Object.fromEntries(answer.headers));
        res.end(Buffer.from(await answer.arrayBuffer()));
      });
    },
  };
}

async function toRequest(req: IncomingMessage) {
  const chunks: Buffer[] = [];
  for await (const chunk of req) chunks.push(chunk as Buffer);
  const type = req.headers['content-type'];
  return new Request('http://localhost/api/assistant', {
    method: req.method,
    headers: type ? { 'content-type': type } : undefined,
    body: chunks.length ? Buffer.concat(chunks) : undefined,
  });
}
