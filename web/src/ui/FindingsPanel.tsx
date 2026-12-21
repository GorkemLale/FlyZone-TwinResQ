import type { Finding, Severity } from '../domain/types';
import { useI18n } from '../i18n';
import { SEVERITY_LABELS, SLOT_LABELS, findingKey, uniqueSlots } from './format';

interface FindingsPanelProps {
  findings: Finding[];
  selectedFindingKey: string | null;
  onToggleFinding: (key: string) => void;
}

function SeverityIcon({ severity }: { severity: Severity }) {
  if (severity === 'error') {
    return (
      <svg className="severity-icon" viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
        <circle cx="8" cy="8" r="7" fill="currentColor" />
        <path d="M5.2 5.2l5.6 5.6M10.8 5.2l-5.6 5.6" stroke="#fff" strokeWidth="1.75" strokeLinecap="round" />
      </svg>
    );
  }
  if (severity === 'warning') {
    return (
      <svg className="severity-icon" viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
        <path d="M8 1.5L14.8 13.5H1.2L8 1.5z" fill="currentColor" />
        <path d="M8 6v3.6M8 11.4v.4" stroke="#fff" strokeWidth="1.75" strokeLinecap="round" />
      </svg>
    );
  }
  return (
    <svg className="severity-icon" viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
      <rect x="1.5" y="1.5" width="13" height="13" rx="3" fill="currentColor" />
      <path d="M8 7v4.2M8 4.8v.4" stroke="#fff" strokeWidth="1.75" strokeLinecap="round" />
    </svg>
  );
}

export function FindingsPanel({ findings, selectedFindingKey, onToggleFinding }: FindingsPanelProps) {
  const i18n = useI18n();
  const { t } = i18n;
  const errorCount = findings.filter((item) => item.severity === 'error').length;
  const warningCount = findings.filter((item) => item.severity === 'warning').length;
  const infoCount = findings.filter((item) => item.severity === 'info').length;

  return (
    <section className="panel findings-panel" aria-labelledby="findings-heading">
      <div className="panel-header">
        <h2 id="findings-heading">{t('Compatibility')}</h2>
        <div className="findings-summary" aria-label={t('Findings summary')}>
          {errorCount > 0 && (
            <span className="summary-pill pill-error">
              {t(errorCount === 1 ? '{0} error' : '{0} errors', errorCount)}
            </span>
          )}
          {warningCount > 0 && (
            <span className="summary-pill pill-warning">
              {t(warningCount === 1 ? '{0} warning' : '{0} warnings', warningCount)}
            </span>
          )}
          {infoCount > 0 && <span className="summary-pill pill-info">{t('{0} info', infoCount)}</span>}
          {findings.length === 0 && <span className="summary-pill pill-ok">{t('Compatible')}</span>}
        </div>
      </div>

      <div className="findings-live" aria-live="polite" aria-atomic="false">
        {findings.length === 0 ? (
          <p className="findings-ok">
            {t('All compatibility checks passed. Every chosen part works together.')}
          </p>
        ) : (
          <ul className="findings-list" aria-label={t('Compatibility findings')}>
            {findings.map((finding, index) => {
              const key = findingKey(finding, index);
              const isSelected = selectedFindingKey === key;
              const slots = uniqueSlots(finding.slots);

              return (
                <li key={key} className="finding-item">
                  <button
                    type="button"
                    className={`finding-card severity-${finding.severity}${isSelected ? ' is-selected' : ''}`}
                    aria-pressed={isSelected}
                    onClick={() => onToggleFinding(key)}
                  >
                    <span className="finding-badge">
                      <SeverityIcon severity={finding.severity} />
                      <span>{t(SEVERITY_LABELS[finding.severity])}</span>
                    </span>
                    <span className="finding-message">{i18n.data(finding.template, finding.args)}</span>
                    {slots.length > 0 && (
                      <span className="finding-slots">
                        {slots.map((slot) => (
                          <span key={slot} className="finding-slot-chip">
                            {t(SLOT_LABELS[slot])}
                          </span>
                        ))}
                      </span>
                    )}
                  </button>
                </li>
              );
            })}
          </ul>
        )}
      </div>
    </section>
  );
}
