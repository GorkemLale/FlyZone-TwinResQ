import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import App from './App';

describe('App shell', () => {
  it('lists every catalog slot', () => {
    render(<App />);
    expect(screen.getByRole('heading', { name: 'FlyZone Drone Builder' })).toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Catalog slots' }).children).toHaveLength(8);
  });
});
