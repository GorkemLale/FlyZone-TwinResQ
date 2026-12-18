import { useState } from 'react';
import type { Build, Evaluation } from '../domain/types';
import { askAssistant, type AssistantReply } from './askAssistant';

interface Props {
  build: Build;
  evaluation: Evaluation;
  onSuggest: (partId: string) => void;
}

export function AssistantPanel(props: Props) {
  // Discard advice for a previous build, including late responses.
  return <QuestionForm key={JSON.stringify([props.build, props.evaluation])} {...props} />;
}

function QuestionForm({ build, evaluation, onSuggest }: Props) {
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
    <section aria-label="Compatibility assistant">
      <label>
        Your question (optional)
        <textarea maxLength={500} value={question} onChange={e => setQuestion(e.target.value)} />
      </label>
      <button type="button" disabled={result === 'loading'} onClick={ask}>
        Ask the assistant
      </button>
      <div aria-live="polite">
        {result === 'loading' && <p>Thinking…</p>}
        {result === 'failed' && <p>The assistant is unavailable right now; the compatibility checks above still work.</p>}
        {result && typeof result === 'object' && <>
          <p>{result.answer}</p>
          <ul>
            {result.suggestions.map(({ partId, reason }, index) => (
              <li key={index}>
                <button type="button" onClick={() => onSuggest(partId)}>{partId}</button> {reason}
              </li>
            ))}
          </ul>
        </>}
      </div>
    </section>
  );
}
