import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import App from './App';

// Independent of what data/parts/catalog.json contains; the empty-catalog
// case is covered in ui/DroneBuilder.test.tsx with an explicit catalog.
describe('App', () => {
  it('renders the drone builder with all 12 slots and the assistant region', () => {
    render(<App />);
    expect(screen.getByRole('heading', { name: 'FlyZone Drone Builder' })).toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Build slots' }).children).toHaveLength(12);
    expect(screen.getByRole('region', { name: 'Assistant' })).toBeInTheDocument();
  });
});
