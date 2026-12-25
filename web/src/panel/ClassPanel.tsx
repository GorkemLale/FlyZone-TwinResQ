import { Fragment, useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { LanguageSwitch, useI18n } from '../i18n';
import type { Key } from '../i18n';
import { askClass } from './askClass';
import type { ClassProblem, ClassReport } from './askClass';
import { average, counts, QUESTIONS } from './results';
import { SurveyResults } from './SurveyResults';
import '../ui/Builder.css';
import './Panel.css';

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

/** Who plays, who asked the in-game helper how much (#213), and what the learners think of the game. */
export function ClassPanel() {
  const { t, lang, isolate, fixed } = useI18n();
  const [password, setPassword] = useState('');
  const [open, setOpen] = useState('');
  const [report, setReport] = useState<ClassReport | null>(null);
  const [problem, setProblem] = useState<ClassProblem | null>(null);

  const load = useCallback(async (secret: string, erase?: 'learners' | 'survey') => {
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
    // A forgotten tab must not use up the free allowance of the records.
    const timer = setInterval(() => { if (!document.hidden) void load(open); }, REFRESH_MS);
    return () => clearInterval(timer);
  }, [open, load]);

  useEffect(() => { document.title = `${t('Class panel')} · FlyZone`; }, [t]);

  async function enter(event: FormEvent) {
    event.preventDefault();
    if (await load(password)) setOpen(password);
  }

  function erase(what: 'learners' | 'survey', question: Key) {
    if (window.confirm(t(question))) void load(open, what);
  }

  const time = new Intl.DateTimeFormat(lang === 'tr' ? 'tr-TR' : 'en-GB', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
  const liking = report && average(counts(report.survey, QUESTIONS[0]));

  return (
    <div className="builder-shell class-panel">
      <header className="builder-header">
        <div className="builder-brand">
          <h1>{t('Class panel')}</h1>
          <p className="builder-subtitle">{t('Who plays, how much they ask the helper, and what they think of the game.')}</p>
        </div>
        <div className="builder-actions"><LanguageSwitch /></div>
      </header>
      <main className="panel-main">
        {!open || !report ? (
          <form className="panel panel-login" onSubmit={enter}>
            <label htmlFor="panel-password">{t('Teacher\'s password')}</label>
            <input id="panel-password" type="password" autoComplete="current-password" value={password}
              onChange={event => setPassword(event.target.value)} />
            <button type="submit" className="btn btn-secondary" disabled={!password}>{t('Open')}</button>
            {problem && <p role="alert" className="panel-problem">{t(PROBLEMS[problem])}</p>}
            <p className="panel-note">{t('This page is for teachers and the team. Learners go here:')} <a href="/kayit">{t('Learner registration')}</a></p>
          </form>
        ) : (
          <>
            <dl className="tiles">
              <div><dt>{t('Class code')}</dt><dd>{isolate(report.code)}</dd></div>
              <div><dt>{t('Learners')}</dt><dd>{report.learners.length}</dd></div>
              <div><dt>{t('Survey answers')}</dt><dd>{report.survey.length}</dd></div>
              <div><dt>{t('"I enjoyed the game"')}</dt><dd>{liking === null ? '–' : isolate(`${fixed(liking, 1)} / 5`)}</dd></div>
              <div><dt>{t('Helper today')}</dt><dd>{report.learners.reduce((sum, l) => sum + l.today, 0)}</dd></div>
              <button type="button" className="btn btn-secondary" onClick={() => void load(open)}>{t('Refresh')}</button>
            </dl>
            {problem && <p role="alert" className="panel-problem">{t(PROBLEMS[problem])}</p>}
            <SurveyResults sheets={report.survey} />
            <section className="panel" aria-labelledby="learners-title">
              <div className="panel-bar">
                <h2 id="learners-title">{t('Learners')}</h2>
                <span>{t('{0} registered, {1} of them have played', report.learners.length, report.learners.filter(l => l.played).length)}</span>
                <a className="btn btn-secondary btn-sm" href="/kayit">{t('Learner registration')}</a>
              </div>
              {report.learners.length === 0 ? <p>{t('Nobody has registered yet. Learners register on this website, or sign in inside the game, with the class code.')}</p> : (
                <div className="panel-scroll">
                  <table className="panel-table">
                    <thead>
                      <tr>
                        <th scope="col">{t('School number')}</th>
                        <th scope="col">{t('Name')}</th>
                        <th scope="col">{t('Has played')}</th>
                        <th scope="col">{t('Last seen')}</th>
                        <th scope="col">{t('Helper today')}</th>
                        <th scope="col">{t('In {0} days', report.keepDays)}</th>
                        <th scope="col">{t('Without an answer')}</th>
                        <th scope="col">{t('Asks most')}</th>
                      </tr>
                    </thead>
                    <tbody>
                      {report.learners.map(l => (
                        <tr key={l.number} className={l.today >= report.perDay ? 'is-full' : undefined}>
                          <th scope="row">{l.number}</th>
                          <td>{l.names.map((name, i) => <Fragment key={name}>{i > 0 && ' / '}<bdi>{name}</bdi></Fragment>)}</td>
                          <td>{t(l.played ? 'yes' : 'not yet')}</td>
                          <td>{isolate(time.format(new Date(l.last)))}</td>
                          <td>{isolate(`${l.today} / ${report.perDay}`)}{l.today >= report.perDay && ' · ' + t('used up')}</td>
                          <td>{l.total}</td>
                          <td>{l.unanswered}</td>
                          <td>{ASKS[l.most] ? t(ASKS[l.most]) : ''}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
              <p className="panel-note">
                {t('Two names in one row: both were typed with the same number. A learner can type the name of another, so do not use this table for marks.')}
                {' '}{t('Records are deleted after {0} days.', report.keepDays)}
                {' '}{t('Visitors who have not signed in, on the website and in the game, had {0} of {1} answers today.', report.web.today, report.webPerDay)}
              </p>
            </section>
            <div className="panel-erase">
              <button type="button" className="btn btn-secondary" onClick={() => erase('learners', 'Delete all names, numbers and counts? This cannot be undone.')}>
                {t('Delete the learners\' records')}
              </button>
              <button type="button" className="btn btn-secondary" onClick={() => erase('survey', 'Delete all answers of the survey? This cannot be undone.')}>
                {t('Delete the survey answers')}
              </button>
            </div>
          </>
        )}
      </main>
    </div>
  );
}
