import { catalog, partsForSlot } from './domain/catalog';
import { SLOTS } from './domain/types';
import './App.css';

// Placeholder shell from the scaffold issue (#19). The builder UI comes in #22.
export default function App() {
  return (
    <main className="app">
      <h1>FlyZone Drone Builder</h1>
      <p>Pick parts, see compatibility live. Work in progress for the UNICEF Venture Fund EOI.</p>
      <ul aria-label="Catalog slots">
        {SLOTS.map((slot) => (
          <li key={slot}>
            {slot}: {partsForSlot(catalog, slot).length} parts
          </li>
        ))}
      </ul>
    </main>
  );
}
