import { catalog } from './domain/catalog';
import { LanguageProvider } from './i18n';
import { DroneBuilder } from './ui/DroneBuilder';

export default function App() {
  return (
    <LanguageProvider>
      <DroneBuilder catalog={catalog} />
    </LanguageProvider>
  );
}
