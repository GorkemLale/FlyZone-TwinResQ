import type { Metrics } from '../domain/types';
import { useI18n } from '../i18n';
import { formatGrams, formatMinutes, formatPercent, formatRatio, formatWatts } from './format';

interface MetricsBarProps {
  metrics: Metrics;
}

export function MetricsBar({ metrics }: MetricsBarProps) {
  const i18n = useI18n();
  const { t } = i18n;
  const items = [
    { id: 'auw', label: t('AUW'), value: formatGrams(i18n, metrics.allUpWeightG), title: t('All-up weight') },
    { id: 'thrust', label: t('Total thrust'), value: formatGrams(i18n, metrics.totalMaxThrustG), title: t('Sum of all 4 motors') },
    { id: 'ratio', label: t('Thrust / weight'), value: formatRatio(i18n, metrics.thrustToWeight), title: t('Thrust-to-weight ratio') },
    { id: 'hover', label: t('Hover throttle'), value: formatPercent(i18n, metrics.hoverThrottle), title: t('Estimated hover throttle') },
    { id: 'time', label: t('Flight time'), value: formatMinutes(i18n, metrics.flightTimeMin), title: t('Estimated hover flight time') },
    {
      id: 'payload',
      label: t('Payload power'),
      value: metrics.payloadPowerW === null ? '—' : formatWatts(i18n, metrics.payloadPowerW),
      title: t('Power drawn by the mission parts'),
    },
  ];

  return (
    <section className="panel metrics-panel" aria-labelledby="metrics-heading">
      <div className="panel-header">
        <h2 id="metrics-heading">{t('Build Metrics')}</h2>
      </div>
      <dl className="metrics-grid">
        {items.map((item) => (
          <div key={item.id} className="metric-item" title={item.title}>
            <dt className="metric-label">{item.label}</dt>
            <dd className="metric-value">{item.value}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}
