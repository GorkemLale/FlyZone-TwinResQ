import { useState } from 'react';
import type { Build, Evaluation } from '../domain/types';
import { askAssistant, type AssistantReply } from './askAssistant';

interface Props {
  build: Build;
  evaluation: Evaluation;
  onSuggest: (partId: string) => void;
  /** Display name for a catalog id; defaults to the id. */
  partName?: (partId: string) => string;
}

export function AssistantPanel(props: Props) {
  // Discard advice for a previous build, including late responses.
  return <QuestionForm key={JSON.stringify([props.build, props.evaluation])} {...props} />;
}

function QuestionForm({ build, evaluation, onSuggest, partName = (id) => id }: Props) {
  const [question, setQuestion] = useState('');
  const [result, setResult] = useState<AssistantReply | 'loading' | 'failed' | null>(null);

  async function ask() {
    setResult('loading');
    try {
      setResult(await askAssistant({ build, ...evaluation, question: question.trim() || undefined }));
    } catch {
      setResult('failed');
    }
  }

  return (
    <section className="assistant-panel" aria-label="Compatibility assistant">
      <h2 className="assistant-title">Ask the assistant</h2>
      <p className="assistant-hint">An AI explains the checks above in plain words. The checks decide; the assistant only advises.</p>
      <label className="assistant-label">
        Your question (optional)
        <textarea className="assistant-input" rows={2} maxLength={500} value={question} onChange={e => setQuestion(e.target.value)} />
      </label>
      <button type="button" className="assistant-ask" disabled={result === 'loading'} onClick={ask}>
        Ask the assistant
      </button>
      <div className="assistant-output" aria-live="polite">
        {result === 'loading' && <p>Thinking…</p>}
        {result === 'failed' && <p className="assistant-unavailable">The assistant is unavailable right now; the compatibility checks above still work.</p>}
        {result && typeof result === 'object' && <>
          <p>{result.answer}</p>
          <ul className="assistant-suggestions">
            {result.suggestions.map(({ partId, reason }, index) => (
              <li key={index}>
                <button type="button" className="assistant-suggestion" onClick={() => onSuggest(partId)}>Use {partName(partId)}</button> {reason}
              </li>
            ))}
          </ul>
        </>}
      </div>
    </section>
  );
}
