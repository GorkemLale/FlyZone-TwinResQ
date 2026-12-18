import type { Metrics } from '../domain/types';
import { formatGrams, formatMinutes, formatPercent, formatRatio, formatWatts } from './format';

interface MetricsBarProps {
  metrics: Metrics;
}

export function MetricsBar({ metrics }: MetricsBarProps) {
  const items = [
    { label: 'AUW', value: formatGrams(metrics.allUpWeightG), title: 'All-up weight' },
    { label: 'Total thrust', value: formatGrams(metrics.totalMaxThrustG), title: 'Sum of all 4 motors' },
    { label: 'Thrust / weight', value: formatRatio(metrics.thrustToWeight), title: 'Thrust-to-weight ratio' },
    { label: 'Hover throttle', value: formatPercent(metrics.hoverThrottle), title: 'Estimated hover throttle' },
    { label: 'Flight time', value: formatMinutes(metrics.flightTimeMin), title: 'Estimated hover flight time' },
    {
      label: 'Payload power',
      value: metrics.payloadPowerW === null ? '—' : formatWatts(metrics.payloadPowerW),
      title: 'Power drawn by the mission parts',
    },
  ];

  return (
    <section className="panel metrics-panel" aria-labelledby="metrics-heading">
      <div className="panel-header">
        <h2 id="metrics-heading">Build Metrics</h2>
      </div>
      <dl className="metrics-grid">
        {items.map((item) => (
          <div key={item.label} className="metric-item" title={item.title}>
            <dt className="metric-label">{item.label}</dt>
            <dd className="metric-value">{item.value}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}
