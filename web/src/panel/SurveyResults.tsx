import { useState } from 'react';
import type { CSSProperties } from 'react';
import { useI18n } from '../i18n';
import { average, centred, counts, csv, QUESTIONS, SCALE, total } from './results';
import type { Sheet } from './results';

function download(name: string, text: string) {
  const link = document.createElement('a');
  link.href = URL.createObjectURL(new Blob([text], { type: 'text/csv;charset=utf-8' }));
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href));
}

/** What the learners think of the game: the survey at its start screen. */
export function SurveyResults({ sheets }: { sheets: readonly Sheet[] }) {
  const { t, lang, isolate, fixed } = useI18n();
  const [picked, setPicked] = useState('');
  const locale = lang === 'tr' ? 'tr-TR' : 'en-GB';
  const date = (day: string) => isolate(new Date(day).toLocaleDateString(locale, { timeZone: 'UTC', day: '2-digit', month: '2-digit', year: 'numeric' }));
  const share = (n: number, of: number) => isolate((of ? n / of : 0).toLocaleString(locale, { style: 'percent' }));

  const days = [...new Set(sheets.map(sheet => sheet.day))];
  const day = days.includes(picked) ? picked : '';
  const shown = day ? sheets.filter(sheet => sheet.day === day) : sheets;
  const scale = SCALE[lang];
  const ratings = QUESTIONS.filter(q => !q.choices).map(q => ({ id: q.id, text: q.text[lang], counts: counts(shown, q) }));
  const choices = QUESTIONS.filter(q => q.choices).map(q => {
    const numbers = counts(shown, q);
    return { id: q.id, text: q.text[lang], all: total(numbers), options: q.choices!.map((c, i) => ({ id: c.id, text: c.text[lang], n: numbers[i] })) };
  });
  const { middle, bars } = centred(ratings.map(r => r.counts));

  return (
    <section className="panel" aria-labelledby="survey-title">
      <div className="panel-bar">
        <h2 id="survey-title">{t('What the learners think')}</h2>
        {sheets.length > 0 && (
          <>
            <label className="panel-day">
              {t('Day')}
              <select className="reference-select" value={day} onChange={event => setPicked(event.target.value)}>
                <option value="">{t('All days')}</option>
                {days.map(each => <option key={each} value={each}>{date(each)}</option>)}
              </select>
            </label>
            <button type="button" className="btn btn-secondary" onClick={() => download(`flyzone-${day || days.at(-1)}.csv`, csv(shown, lang, t('Day')))}>
              {t('Download for Excel')}
            </button>
          </>
        )}
      </div>
      {sheets.length === 0 ? <p>{t('Nobody has filled in the survey yet. It is on the start screen of the game.')}</p> : (
        <>
          <p className="panel-note">{t('{0} answers. They carry no names: nobody can see who said what.', shown.length)}</p>
          <ul className="legend" aria-hidden="true">
            {scale.map((word, i) => <li key={word}><i className={`rate-${i + 1}`} />{word}</li>)}
            <li className="legend-average">{t('Average, out of 5')}</li>
          </ul>
          <ul className="ratings" style={{ '--middle': `${middle}%` } as CSSProperties}>
            {ratings.map((rating, row) => {
              const mean = average(rating.counts);
              const { start, parts } = bars[row], first = parts.findIndex(width => width > 0);
              return (
                <li key={rating.id}>
                  <span className="rating-text">{rating.text}</span>
                  <div className="rating-bar" tabIndex={0} role="img" aria-label={scale.map((word, i) => `${word}: ${rating.counts[i]}`).join(', ')}>
                    {parts.map((width, i) => width > 0 && (
                      <span key={i} style={{ width: `${width}%`, marginInlineStart: i === first ? `${start}%` : 0 }}><i className={`rate-${i + 1}`} /></span>
                    ))}
                    <div className="tip">
                      {scale.map((word, i) => (
                        <p key={word}><i className={`rate-${i + 1}`} /><strong>{rating.counts[i]}</strong> {word} · {share(rating.counts[i], total(rating.counts))}</p>
                      ))}
                    </div>
                  </div>
                  <strong className="rating-average">{mean === null ? '–' : fixed(mean, 1)}</strong>
                </li>
              );
            })}
          </ul>
          <div className="choices">
            {choices.map(({ id, text, all, options }) => {
              const most = Math.max(1, ...options.map(o => o.n));
              return (
                <div key={id}>
                  <h3>{text}</h3>
                  <ul>
                    {[...options].sort((a, b) => b.n - a.n).map(option => (
                      <li key={option.id} tabIndex={0}>
                        <span>{option.text}</span>
                        <div className="choice-bar"><i style={{ width: `${100 * option.n / most}%` }} /></div>
                        <strong>{option.n}</strong>
                        <div className="tip"><p><strong>{share(option.n, all)}</strong> {option.text}</p></div>
                      </li>
                    ))}
                  </ul>
                </div>
              );
            })}
          </div>
          <details>
            <summary>{t('Show as tables')}</summary>
            <div className="panel-scroll">
              <table className="panel-table">
                <thead><tr><td />{scale.map(word => <th key={word} scope="col">{word}</th>)}<th scope="col">{t('Average, out of 5')}</th></tr></thead>
                <tbody>
                  {ratings.map(rating => {
                    const mean = average(rating.counts);
                    return (
                      <tr key={rating.id}><th scope="row">{rating.text}</th>{rating.counts.map((n, i) => <td key={i}>{n}</td>)}<td>{mean === null ? '–' : fixed(mean, 1)}</td></tr>
                    );
                  })}
                </tbody>
              </table>
              {choices.map(({ id, text, all, options }) => (
                <table key={id} className="panel-table">
                  <thead><tr><th scope="col">{text}</th><th scope="col">{t('Answers')}</th><td /></tr></thead>
                  <tbody>{options.map(o => <tr key={o.id}><th scope="row">{o.text}</th><td>{o.n}</td><td>{share(o.n, all)}</td></tr>)}</tbody>
                </table>
              ))}
            </div>
          </details>
        </>
      )}
    </section>
  );
}
