import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { CODE_LIMIT, NAME_LIMIT, NUMBER_LIMIT, readName, readNumber } from '../domain/learner';
import { LanguageSwitch, useI18n } from '../i18n';
import type { Key } from '../i18n';
import { askToJoin } from './askToJoin';
import type { JoinProblem } from './askToJoin';
import drone from './drone.jpg';
import '../ui/Builder.css';
import './Join.css';

/** Always the newest version. This repository is public, so learners need no account for it. */
const GAME_DOWNLOAD = 'https://github.com/GorkemLale/FlyZone-TwinResQ-indir/releases/latest/download/FlyZone-TwinResQ.exe';

const EMPTY = { name: '', number: '', code: '' };
type Field = keyof typeof EMPTY;
type Problem = Field | JoinProblem;

const FIELDS: { id: Field; label: Key; limit: number }[] = [
  { id: 'name', label: 'Your name and the first letter of your surname', limit: NAME_LIMIT },
  { id: 'number', label: 'Your school number', limit: NUMBER_LIMIT },
  { id: 'code', label: 'Class code (your teacher has it)', limit: CODE_LIMIT },
];

const PROBLEMS: Record<Problem, Key> = {
  name: 'Write your name with letters, for example Ayşe K.',
  number: 'Write your school number with digits only.',
  code: 'The class code is not right. Ask your teacher for it.',
  closed: 'Registration is not open yet. Ask your teacher when it starts.',
  busy: 'Many learners are registering right now. Try again in a minute.',
  unavailable: 'That did not work. Check your internet connection and try again.',
};

/** Learners register here, then sign in to the game with the same three things. */
export function JoinPage() {
  const { t, isolate } = useI18n();
  const [typed, setTyped] = useState(EMPTY);
  const [problem, setProblem] = useState<Problem | null>(null);
  const [sending, setSending] = useState(false);
  // Undefined while nobody has registered yet, null when it is the next learner's turn.
  const [registered, setRegistered] = useState<typeof EMPTY | null>();
  const form = useRef<HTMLFormElement>(null), done = useRef<HTMLHeadingElement>(null);

  useEffect(() => { document.title = `${t('Learner registration')} · FlyZone`; }, [t]);
  useEffect(() => {
    if (registered) done.current?.focus();
    if (registered === null) form.current?.querySelector('input')?.focus();
  }, [registered]);

  function refuse(why: Problem) {
    setProblem(why);
    form.current?.querySelector<HTMLInputElement>(`#join-${why}`)?.focus();
  }

  async function register(event: FormEvent) {
    event.preventDefault();
    const name = readName(typed.name), number = readNumber(typed.number), code = typed.code.trim();
    if (!name) return refuse('name');
    if (!number) return refuse('number');
    if (!code) return refuse('code');
    setProblem(null);
    setSending(true);
    const refused = await askToJoin(name, number, code);
    setSending(false);
    if (refused) return refuse(refused);
    setRegistered({ name, number, code });
    // The next learner at this device is in the same class.
    setTyped({ ...EMPTY, code });
  }

  return (
    <div className="builder-shell join-page">
      <header className="builder-header">
        <div className="builder-brand">
          <h1>{t('Learner registration')}</h1>
          <p className="builder-subtitle">{t('Build your drone, fly it and find the missing people.')}</p>
        </div>
        <div className="builder-actions"><LanguageSwitch /></div>
      </header>
      <main className="join-main">
        {registered ? (
          <section className="panel">
            <h2 ref={done} tabIndex={-1} className="join-done">✓ {t('You are registered, {0}!', registered.name)}</h2>
            <p>{t('Write the same in the game:')}</p>
            <dl className="join-same">
              {FIELDS.map(({ id, label }) => <div key={id}><dt>{t(label)}</dt><dd>{isolate(registered[id])}</dd></div>)}
            </dl>
            <button type="button" className="btn btn-secondary" onClick={() => setRegistered(null)}>{t('Register another learner')}</button>
          </section>
        ) : (
          <form ref={form} className="panel join-form" onSubmit={register} noValidate>
            {FIELDS.map(({ id, label, limit }) => (
              <div key={id}>
                <label htmlFor={`join-${id}`}>{t(label)}</label>
                {/* No suggestions: a shared computer would offer the names of the others. */}
                <input id={`join-${id}`} value={typed[id]} maxLength={limit} autoComplete="off" spellCheck={false}
                  inputMode={id === 'number' ? 'numeric' : 'text'} aria-invalid={problem === id}
                  aria-describedby={problem === id ? 'join-problem' : undefined}
                  onChange={event => setTyped({ ...typed, [id]: event.target.value })} />
              </div>
            ))}
            {problem && <p id="join-problem" role="alert" className="join-problem">{t(PROBLEMS[problem])}</p>}
            <button type="submit" className="btn btn-primary" disabled={sending}>{t(sending ? 'One moment…' : 'Register')}</button>
            <p className="join-note">
              {t('Your name and number go to your class\'s list. Your teacher and the FlyZone team see them. They are deleted 30 days after you last play. You need no password, and you can also play without registering.')}
            </p>
          </form>
        )}
        <section className="panel" aria-labelledby="join-steps">
          <img src={drone} alt="" width={910} height={530} />
          <h2 id="join-steps">{t('How to play')}</h2>
          <ol className="join-steps">
            <li>
              <h3>{t('Open the game')}</h3>
              <p>{t('It runs on a Windows computer, not on a phone. At school, double-click FlyZone-TwinResQ. If you cannot find it, ask your teacher.')}</p>
              <a className="btn btn-secondary" href={GAME_DOWNLOAD}>{t('Download for home')}</a>
              <p className="join-note">{t('For Windows 10 or 11, about 50 MB. Ask a grown-up first, then double-click the file. If Windows warns you, choose "More info", then "Run anyway": the game is not signed yet.')}</p>
            </li>
            <li>
              <h3>{t('Sign in')}</h3>
              <p>{t('The start screen asks who is playing. If it does not, press N. Write the name, number and class code you registered with.')}</p>
            </li>
            <li>
              <h3>{t('Build and fly your drone')}</h3>
              <p>{t('Before you leave, the game shows you a short survey. Your answers are sent without your name.')}</p>
            </li>
          </ol>
          <p>{t('No computer at hand? You can choose the parts of a drone here, on a phone too:')} <a href="/">{t('FlyZone Drone Builder')}</a></p>
        </section>
      </main>
    </div>
  );
}
