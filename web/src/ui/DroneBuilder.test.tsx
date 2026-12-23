import { fireEvent, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import type { Catalog } from '../domain/types';
import { fixtureCatalog } from '../test/fixtures';
import { DroneBuilder } from './DroneBuilder';

const emptyCatalog: Catalog = { version: 1, parts: [], referenceBuilds: [] };

function getSlotCard(slot: string): HTMLElement {
  const list = screen.getByRole('list', { name: 'Build slots' });
  const card = list.querySelector<HTMLElement>(`[data-slot="${slot}"]`);
  if (!card) throw new Error(`Slot card not found: ${slot}`);
  return card;
}

describe('DroneBuilder', () => {
  it('handles an empty catalog gracefully and shows placeholder metrics', () => {
    render(<DroneBuilder catalog={emptyCatalog} />);
    expect(screen.getByText(/no parts in the catalog yet/i)).toBeInTheDocument();
    expect(screen.getByLabelText('Load reference build')).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Reset' })).toBeDisabled();

    const metrics = screen.getByRole('region', { name: 'Build Metrics' });
    expect(within(metrics).getAllByText('—')).toHaveLength(5);
  });

  it('adds, replaces, and removes a part using buttons', async () => {
    const user = userEvent.setup();
    render(<DroneBuilder catalog={fixtureCatalog} />);

    await user.click(screen.getByRole('tab', { name: /frame/i }));
    await user.click(screen.getByRole('button', { name: 'Add Fixture 550 frame' }));

    const frameSlot = getSlotCard('frame');
    expect(within(frameSlot).getByText('Fixture 550 frame')).toBeInTheDocument();
    expect(screen.getByText('1 / 6 required')).toBeInTheDocument();
    const metrics = screen.getByRole('region', { name: 'Build Metrics' });
    expect(within(metrics).getByText('600 g')).toBeInTheDocument();

    await user.click(
      screen.getByRole('button', { name: 'Replace frame with Fixture 250 frame' }),
    );
    expect(within(frameSlot).getByText('Fixture 250 frame')).toBeInTheDocument();
    expect(within(metrics).getByText('120 g')).toBeInTheDocument();

    await user.click(within(frameSlot).getByRole('button', { name: /remove/i }));
    expect(within(frameSlot).queryByText('Fixture 250 frame')).not.toBeInTheDocument();
    expect(screen.getByText('0 / 6 required')).toBeInTheDocument();
  });

  it('loads the reference build, computes metrics, and resets cleanly', async () => {
    const user = userEvent.setup();
    render(<DroneBuilder catalog={fixtureCatalog} />);

    await user.selectOptions(screen.getByLabelText('Load reference build'), 'fixture-good-build');

    expect(screen.getByText('6 / 6 required')).toBeInTheDocument();
    expect(within(getSlotCard('frame')).getByText('Fixture 550 frame')).toBeInTheDocument();
    expect(within(getSlotCard('motor')).getByText('Fixture 4S motor')).toBeInTheDocument();
    expect(within(getSlotCard('battery')).getByText('Fixture 4S 5000 mAh')).toBeInTheDocument();

    const metrics = screen.getByRole('region', { name: 'Build Metrics' });
    expect(within(metrics).getByText('1,720 g')).toBeInTheDocument();
    expect(within(metrics).getByText('6,000 g')).toBeInTheDocument();
    expect(within(metrics).getByText('3.49:1')).toBeInTheDocument();
    expect(within(metrics).getByText('29%')).toBeInTheDocument();
    expect(within(metrics).getByText('15.0 min')).toBeInTheDocument();

    expect(screen.getByText(/all compatibility checks passed/i)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Reset' }));
    expect(screen.getByText('0 / 6 required')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Reset' })).toBeDisabled();
  });

  it('shows findings for an incompatible build, highlights slots on click, and clears after fixing', async () => {
    const user = userEvent.setup();
    render(<DroneBuilder catalog={fixtureCatalog} />);

    await user.selectOptions(screen.getByLabelText('Load reference build'), 'fixture-good-build');
    expect(screen.getByText(/all compatibility checks passed/i)).toBeInTheDocument();

    // Swap in a 6S battery against the 4S motor.
    await user.click(screen.getByRole('tab', { name: /battery/i }));
    await user.click(
      screen.getByRole('button', { name: 'Replace battery with Fixture 6S 5000 mAh' }),
    );

    const findingButton = screen.getByRole('button', {
      name: /fixture 6s 5000 mah battery has 6 cells/i,
    });
    expect(findingButton).toBeInTheDocument();
    expect(within(findingButton).getByText('Error')).toBeInTheDocument();
    expect(within(findingButton).getByText('Battery')).toBeInTheDocument();
    expect(within(findingButton).getByText('Motors')).toBeInTheDocument();

    // Clicking the finding highlights both involved slots.
    await user.click(findingButton);
    expect(getSlotCard('battery')).toHaveAttribute('data-highlighted', 'true');
    expect(getSlotCard('motor')).toHaveAttribute('data-highlighted', 'true');
    expect(getSlotCard('frame')).not.toHaveAttribute('data-highlighted');

    // Fix by swapping back to the 4S battery.
    await user.click(
      screen.getByRole('button', { name: 'Replace battery with Fixture 4S 5000 mAh' }),
    );
    expect(
      screen.queryByRole('button', { name: /fixture 6s 5000 mah battery has 6 cells/i }),
    ).not.toBeInTheDocument();
    expect(screen.getByText(/all compatibility checks passed/i)).toBeInTheDocument();
  });

  it('supports dragging a part onto its matching slot and ignores mismatched slots', () => {
    render(<DroneBuilder catalog={fixtureCatalog} />);

    const store: Record<string, string> = {};
    const dataTransfer = {
      setData: (type: string, value: string) => {
        store[type] = value;
      },
      getData: (type: string) => store[type] ?? '',
      effectAllowed: 'none',
      dropEffect: 'none',
    };

    const motorCard = screen
      .getByRole('button', { name: 'Add Fixture 4S motor' })
      .closest('article');
    if (!motorCard) throw new Error('Motor card not found');

    fireEvent.dragStart(motorCard, { dataTransfer });

    // Mismatched drop onto frame slot is ignored.
    const frameSlot = getSlotCard('frame');
    fireEvent.dragOver(frameSlot, { dataTransfer });
    fireEvent.drop(frameSlot, { dataTransfer });
    expect(within(frameSlot).queryByText('Fixture 4S motor')).not.toBeInTheDocument();

    // Matching drop onto motor slot adds the part.
    const motorSlot = getSlotCard('motor');
    fireEvent.dragOver(motorSlot, { dataTransfer });
    fireEvent.drop(motorSlot, { dataTransfer });
    expect(within(motorSlot).getByText('Fixture 4S motor')).toBeInTheDocument();
  });
});
