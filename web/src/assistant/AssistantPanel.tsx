import { useId, useState } from 'react';
import type { Build, Evaluation } from '../domain/types';
import { useI18n } from '../i18n';
import { askAssistant, type AssistantReply } from './askAssistant';

interface Props {
  build: Build;
  evaluation: Evaluation;
  onSuggest: (partId: string) => void;
  /** Display name for a catalog id; defaults to the id. */
  partName?: (partId: string) => string;
}

export function AssistantPanel(props: Props) {
  const { lang } = useI18n();
  // Discard advice for a previous build or language, including late responses.
  return <QuestionForm key={JSON.stringify([props.build, props.evaluation, lang])} {...props} />;
}

function QuestionForm({ build, evaluation, onSuggest, partName = (id) => id }: Props) {
  const [question, setQuestion] = useState('');
  const [result, setResult] = useState<AssistantReply | 'loading' | 'failed' | null>(null);
  const { t, lang } = useI18n();
  const privacy = useId();

  async function ask() {
    setResult('loading');
    try {
      setResult(await askAssistant({ build, ...evaluation, question: question.trim() || undefined, language: lang }));
    } catch {
      setResult('failed');
    }
  }

  return (
    <section className="assistant-panel" aria-label={t('Compatibility assistant')}>
      <h2 className="assistant-title">{t('Ask the assistant')}</h2>
      <p className="assistant-hint">{t('An AI explains the checks above in plain words. The checks decide; the assistant only advises.')}</p>
      <label className="assistant-label">
        {t('Your question (optional)')}
        <textarea className="assistant-input" rows={2} maxLength={500} aria-describedby={privacy} value={question} onChange={e => setQuestion(e.target.value)} />
      </label>
      <p className="assistant-hint" id={privacy}>{t('Do not write your name or other personal details here.')}</p>
      <button type="button" className="assistant-ask" disabled={result === 'loading'} onClick={ask}>
        {t('Ask the assistant')}
      </button>
      <div className="assistant-output" aria-live="polite">
        {result === 'loading' && <p>{t('Thinking…')}</p>}
        {result === 'failed' && <p className="assistant-unavailable">{t('The assistant is unavailable right now; the compatibility checks above still work.')}</p>}
        {result && typeof result === 'object' && <>
          <p>{result.answer}</p>
          <ul className="assistant-suggestions">
            {result.suggestions.map(({ partId, reason }, index) => (
              <li key={index}>
                <button type="button" className="assistant-suggestion" onClick={() => onSuggest(partId)}>{t('Use {0}', partName(partId))}</button> {reason}
              </li>
            ))}
          </ul>
        </>}
      </div>
    </section>
  );
}
