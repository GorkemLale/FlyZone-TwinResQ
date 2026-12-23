import { catalog } from './domain/catalog';
import { LanguageProvider } from './i18n';
import { TeacherPage } from './teacher/TeacherPage';
import { DroneBuilder } from './ui/DroneBuilder';

// Two pages are not worth a router; the server gives this app for every address (netlify.toml).
const teacher = () => /^\/(ogretmen|teacher)\/?$/.test(window.location.pathname);

export default function App() {
  return (
    <LanguageProvider>
      {teacher() ? <TeacherPage /> : <DroneBuilder catalog={catalog} />}
    </LanguageProvider>
  );
}
