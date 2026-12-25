import type { ReactNode } from 'react';
import { catalog } from './domain/catalog';
import { LanguageProvider } from './i18n';
import { JoinPage } from './join/JoinPage';
import { ClassPanel } from './panel/ClassPanel';
import { DroneBuilder } from './ui/DroneBuilder';

// Three pages are not worth a router; the server gives this app for every address (netlify.toml, wrangler.jsonc).
function page(address: string): ReactNode {
  if (/^\/(panel|ogretmen|teacher)\/?$/.test(address)) return <ClassPanel />;
  if (/^\/(kayit|katil|join)\/?$/.test(address)) return <JoinPage />;
  return <DroneBuilder catalog={catalog} />;
}

export default function App() {
  return <LanguageProvider>{page(window.location.pathname)}</LanguageProvider>;
}
