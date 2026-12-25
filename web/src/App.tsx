import { catalog } from './domain/catalog';
import { LanguageProvider } from './i18n';
import { ClassPanel } from './panel/ClassPanel';
import { DroneBuilder } from './ui/DroneBuilder';

// Two pages are not worth a router; the server gives this app for every address (netlify.toml, wrangler.jsonc).
const panel = () => /^\/(panel|ogretmen|teacher)\/?$/.test(window.location.pathname);

export default function App() {
  return (
    <LanguageProvider>
      {panel() ? <ClassPanel /> : <DroneBuilder catalog={catalog} />}
    </LanguageProvider>
  );
}
