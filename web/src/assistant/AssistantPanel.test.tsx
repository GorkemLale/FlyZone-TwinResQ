import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { AssistantPanel } from './AssistantPanel';
import { askAssistant } from './askAssistant';

vi.mock('./askAssistant', () => ({ askAssistant: vi.fn() }));
afterEach(cleanup);

const evaluation = {
  findings: [],
  metrics: { allUpWeightG: null, totalMaxThrustG: null, thrustToWeight: null,
    hoverThrottle: null, flightTimeMin: null, payloadPowerW: null },
};

it('keeps the panel usable after a failure', async () => {
  vi.mocked(askAssistant).mockRejectedValueOnce(new Error());
  render(<AssistantPanel build={{}} evaluation={evaluation} onSuggest={vi.fn()} />);
  const button = screen.getByRole('button');
  fireEvent.click(button);
  expect(button).toBeDisabled();
  expect(await screen.findByText('The assistant is unavailable right now; the compatibility checks above still work.')).toBeVisible();
  expect(button).toBeEnabled();
});

it('asks the learner to keep personal details out of the question', () => {
  render(<AssistantPanel build={{}} evaluation={evaluation} onSuggest={vi.fn()} />);
  expect(screen.getByRole('textbox')).toHaveAccessibleDescription('Do not write your name or other personal details here.');
});

it('passes a selected suggestion to the builder', async () => {
  const select = vi.fn();
  vi.mocked(askAssistant).mockResolvedValueOnce({
    answer: 'Try this', suggestions: [{ partId: 'frame-a', reason: 'Example' }],
  });
  render(<AssistantPanel build={{}} evaluation={evaluation} onSuggest={select} />);
  fireEvent.click(screen.getByRole('button'));
  fireEvent.click(await screen.findByRole('button', { name: 'Use frame-a' }));
  expect(select).toHaveBeenCalledWith('frame-a');
});
