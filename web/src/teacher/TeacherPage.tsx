import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { LanguageSwitch, useI18n } from '../i18n';
import type { Key } from '../i18n';
import { askClass } from './askClass';
import type { ClassProblem, ClassReport } from './askClass';
import '../ui/Builder.css';
import './Teacher.css';

const REFRESH_MS = 60_000;

const PROBLEMS: Record<ClassProblem, Key> = {
  password: 'Wrong password.',
  closed: 'This page is not set up yet. The class code and the teacher\'s password are missing on the server.',
  busy: 'Too many tries. Wait a minute.',
  unavailable: 'The records cannot be reached right now. Try again.',
};

const ASKS: Record<string, Key> = {
  why: 'Why does it matter?', fix: 'How do I fix it?', part: 'What does this part do?', quiz: 'Quiz',
};

/** Who asked the in-game helper how much (#213). */
export function TeacherPage() {
  const { t, lang, isolate } = useI18n();
  const [password, setPassword] = useState('');
  const [open, setOpen] = useState('');
  const [report, setReport] = useState<ClassReport | null>(null);
  const [problem, setProblem] = useState<ClassProblem | null>(null);

  const load = useCallback(async (secret: string, erase = false) => {
    const answer = await askClass(secret, erase);
    if (typeof answer === 'string') {
      setProblem(answer);
      return false;
    }
    setProblem(null);
    setReport(answer);
    return true;
  }, []);

  useEffect(() => {
    if (!open) return;
    const timer = setInterval(() => void load(open), REFRESH_MS);
    return () => clearInterval(timer);
  }, [open, load]);

  async function enter(event: FormEvent) {
    event.preventDefault();
    if (await load(password)) setOpen(password);
  }

  function erase() {
    if (window.confirm(t('Delete all names, numbers and counts? This cannot be undone.'))) void load(open, true);
  }

  const time = new Intl.DateTimeFormat(lang === 'tr' ? 'tr-TR' : 'en-GB', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
  const classToday = report?.learners.reduce((sum, l) => sum + l.today, 0) ?? 0;

  return (
    <div className="builder-shell teacher">
      <header className="builder-header">
        <div className="builder-brand">
          <h1>{t('Teacher\'s page')}</h1>
          <p className="builder-subtitle">{t('Who asked the helper in the game, and how much.')}</p>
        </div>
        <div className="builder-actions"><LanguageSwitch /></div>
      </header>
      <main className="teacher-main">
        {!open || !report ? (
          <form className="panel teacher-login" onSubmit={enter}>
            <label htmlFor="teacher-password">{t('Teacher\'s password')}</label>
            <input id="teacher-password" type="password" autoComplete="current-password" value={password}
              onChange={event => setPassword(event.target.value)} />
            <button type="submit" className="btn btn-secondary" disabled={!password}>{t('Open')}</button>
            {problem && <p role="alert" className="teacher-problem">{t(PROBLEMS[problem])}</p>}
          </form>
        ) : (
          <section className="panel" aria-label={t('Questions to the helper')}>
            <div className="teacher-totals">
              <p>{t('Answers to the class today')} <strong>{classToday}</strong></p>
              <p>{t('On the website')} <strong>{isolate(`${report.web.today} / ${report.webPerDay}`)}</strong></p>
              <button type="button" className="btn btn-secondary" onClick={() => void load(open)}>{t('Refresh')}</button>
            </div>
            {problem && <p role="alert" className="teacher-problem">{t(PROBLEMS[problem])}</p>}
            {report.learners.length === 0 ? <p>{t('Nobody has asked the helper yet.')}</p> : (
              <div className="teacher-scroll">
                <table className="teacher-table">
                  <thead>
                    <tr>
                      <th scope="col">{t('School number')}</th>
                      <th scope="col">{t('Name')}</th>
                      <th scope="col">{t('Today')}</th>
                      <th scope="col">{t('In {0} days', report.keepDays)}</th>
                      <th scope="col">{t('Without an answer')}</th>
                      <th scope="col">{t('Asks most')}</th>
                      <th scope="col">{t('Last question')}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {report.learners.map(l => (
                      <tr key={l.number} className={l.today >= report.perDay ? 'is-full' : undefined}>
                        <th scope="row">{l.number}</th>
                        <td>{l.names.map(isolate).join(' / ')}</td>
                        <td>{isolate(`${l.today} / ${report.perDay}`)}{l.today >= report.perDay && ' · ' + t('used up')}</td>
                        <td>{l.total}</td>
                        <td>{l.unanswered}</td>
                        <td>{ASKS[l.most] ? t(ASKS[l.most]) : ''}</td>
                        <td>{isolate(time.format(new Date(l.last)))}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <p className="teacher-note">
              {t('Two names in one row: two learners typed the same number. A learner can type the name of another, so do not use this table for marks.')}
              {' '}{t('Records are deleted after {0} days.', report.keepDays)}
            </p>
            <button type="button" className="btn btn-secondary teacher-erase" onClick={erase}>{t('Delete all records')}</button>
          </section>
        )}
      </main>
    </div>
  );
}
