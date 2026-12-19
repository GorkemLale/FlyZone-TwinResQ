import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import App from './App';
import { STORAGE_KEY } from './i18n';

// Independent of what data/parts/catalog.json contains; the empty-catalog
// case is covered in ui/DroneBuilder.test.tsx with an explicit catalog.
describe('App', () => {
  it('renders the builder in Turkish on a first visit, with all 12 slots and the assistant region', () => {
    render(<App />);
    expect(screen.getByRole('heading', { name: 'FlyZone Dron Atölyesi' })).toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Dron yuvaları' }).children).toHaveLength(12);
    expect(screen.getByRole('region', { name: 'Asistan' })).toBeInTheDocument();
    expect(document.documentElement.lang).toBe('tr');
    expect(document.title).toBe('FlyZone Dron Atölyesi');
  });

  it('switches to English, keeps it after a reload, and switches back', async () => {
    const user = userEvent.setup();
    const { unmount } = render(<App />);

    await user.click(screen.getByRole('button', { name: 'Switch to English' }));
    expect(screen.getByRole('heading', { name: 'FlyZone Drone Builder' })).toBeInTheDocument();
    expect(localStorage.getItem(STORAGE_KEY)).toBe('en');
    expect(document.documentElement.lang).toBe('en');
    expect(document.title).toBe('FlyZone Drone Builder');

    unmount();
    render(<App />);
    expect(screen.getByRole('list', { name: 'Build slots' }).children).toHaveLength(12);

    await user.click(screen.getByRole('button', { name: 'Türkçeye geç' }));
    expect(screen.getByRole('heading', { name: 'FlyZone Dron Atölyesi' })).toBeInTheDocument();
    expect(localStorage.getItem(STORAGE_KEY)).toBe('tr');
  });
});
