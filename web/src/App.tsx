import { catalog } from './domain/catalog';
import { DroneBuilder } from './ui/DroneBuilder';

export default function App() {
  return <DroneBuilder catalog={catalog} />;
}
