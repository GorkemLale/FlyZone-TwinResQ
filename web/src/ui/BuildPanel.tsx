import { useState } from 'react';
import type { DragEvent, KeyboardEvent } from 'react';
import { findPart } from '../domain/catalog';
import { REQUIRED_SLOTS, SLOTS } from '../domain/types';
import { useI18n } from '../i18n';
import type { Build, Catalog, Finding, Severity, Slot } from '../domain/types';
import {
  DRAG_MIME,
  SEVERITY_RANK,
  SLOT_LABELS,
  SLOT_SINGULAR,
  formatMass,
  formatSpecs,
  isRequiredSlot,
  parseDragPayload,
  partQuantity,
  slotQuantityHint,
} from './format';

interface BuildPanelProps {
  catalog: Catalog;
  build: Build;
  findings: Finding[];
  highlightedSlots: ReadonlySet<Slot>;
  draggingSlot: Slot | null;
  onDropPart: (slot: Slot, partId: string) => void;
  onRemove: (slot: Slot) => void;
  onSelectSlot: (slot: Slot) => void;
}

function highestCompatibilitySeverity(slot: Slot, findings: Finding[]): Severity | null {
  let worst: Severity | null = null;
  for (const item of findings) {
    if (item.ruleId === 'missing-slot') continue;
    if (!item.slots.includes(slot)) continue;
    if (worst === null || SEVERITY_RANK[item.severity] < SEVERITY_RANK[worst]) {
      worst = item.severity;
    }
  }
  return worst;
}

export function BuildPanel({
  catalog,
  build,
  findings,
  highlightedSlots,
  draggingSlot,
  onDropPart,
  onRemove,
  onSelectSlot,
}: BuildPanelProps) {
  const [dragOverSlot, setDragOverSlot] = useState<Slot | null>(null);
  const i18n = useI18n();
  const { t } = i18n;

  const filledRequired = REQUIRED_SLOTS.filter((slot) => Boolean(findPart(catalog, build[slot]))).length;

  const handleDragOver = (event: DragEvent<HTMLElement>, slot: Slot) => {
    if (draggingSlot !== null && draggingSlot !== slot) return;
    event.preventDefault();
    event.dataTransfer.dropEffect = 'copy';
    if (dragOverSlot !== slot) setDragOverSlot(slot);
  };

  const handleDragLeave = (event: DragEvent<HTMLElement>, slot: Slot) => {
    const related = event.relatedTarget as Node | null;
    if (related && event.currentTarget.contains(related)) return;
    if (dragOverSlot === slot) setDragOverSlot(null);
  };

  const handleDrop = (event: DragEvent<HTMLElement>, slot: Slot) => {
    event.preventDefault();
    setDragOverSlot(null);
    const raw = event.dataTransfer.getData(DRAG_MIME) || event.dataTransfer.getData('text/plain');
    const payload = parseDragPayload(raw);
    if (!payload || payload.slot !== slot) return;
    const part = findPart(catalog, payload.partId);
    if (!part || part.slot !== slot) return;
    onDropPart(slot, part.id);
  };

  const handleCardKeyDown = (event: KeyboardEvent<HTMLElement>, slot: Slot) => {
    if (event.target !== event.currentTarget) return;
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      onSelectSlot(slot);
    }
  };

  return (
    <section className="panel build-panel" aria-labelledby="build-heading">
      <div className="panel-header">
        <h2 id="build-heading">{t('Your Build')}</h2>
        <span className="panel-meta">
          {t('{0} / {1} required', filledRequired, REQUIRED_SLOTS.length)}
        </span>
      </div>

      <ul className="slot-grid" aria-label={t('Build slots')}>
        {SLOTS.map((slot) => {
          const part = findPart(catalog, build[slot]);
          const required = isRequiredSlot(slot);
          const highlighted = highlightedSlots.has(slot);
          const isDropActive = dragOverSlot === slot;
          const isDropReady = draggingSlot === slot && !isDropActive;
          const severity = part ? highestCompatibilitySeverity(slot, findings) : null;
          const qtyHint = slotQuantityHint(slot);
          const label = t(SLOT_LABELS[slot]);
          const singular = t(SLOT_SINGULAR[slot]);

          const cardClasses = [
            'slot-card',
            part ? 'is-filled' : 'is-empty',
            highlighted ? 'is-highlighted' : '',
            isDropActive ? 'is-drop-active' : '',
            isDropReady ? 'is-drop-ready' : '',
            severity ? `has-${severity}` : '',
          ]
            .filter(Boolean)
            .join(' ');

          const ariaLabel = part
            ? t(required ? '{0} slot (required): {1}' : '{0} slot (optional): {1}', label, part.name)
            : t(required
              ? '{0} slot (required): empty. Press Enter to browse {1} parts.'
              : '{0} slot (optional): empty. Press Enter to browse {1} parts.', label, singular);

          return (
            <li
              key={slot}
              className={cardClasses}
              tabIndex={0}
              aria-label={ariaLabel}
              data-slot={slot}
              data-highlighted={highlighted ? 'true' : undefined}
              onClick={(event) => {
                if ((event.target as HTMLElement).closest('button')) return;
                onSelectSlot(slot);
              }}
              onKeyDown={(event) => handleCardKeyDown(event, slot)}
              onDragOver={(event) => handleDragOver(event, slot)}
              onDragLeave={(event) => handleDragLeave(event, slot)}
              onDrop={(event) => handleDrop(event, slot)}
            >
              <div className="slot-card-header">
                <div className="slot-title-group">
                  <span className="slot-name">{label}</span>
                  {qtyHint && <span className="slot-qty">{qtyHint}</span>}
                </div>
                <span className={`slot-badge ${required ? 'badge-required' : 'badge-optional'}`}>
                  {t(required ? 'Required' : 'Optional')}
                </span>
              </div>

              {part ? (
                <div className="slot-body">
                  <p className="slot-part-name"><bdi>{part.name}</bdi></p>
                  <p className="slot-part-meta">
                    <bdi>{part.manufacturer}</bdi> · {formatMass(i18n, part.massG, partQuantity(part))}
                  </p>
                  <p className="slot-part-specs">{formatSpecs(i18n, part).slice(0, 2).join(' · ')}</p>
                  <div className="slot-actions">
                    <button
                      type="button"
                      className="btn btn-sm btn-ghost"
                      aria-label={t('Remove {0} from {1}', part.name, label)}
                      onClick={() => onRemove(slot)}
                    >
                      {t('Remove')}
                    </button>
                  </div>
                </div>
              ) : (
                <div className="slot-empty">
                  <p>
                    {isDropActive
                      ? t('Drop to assign {0}', singular)
                      : t('Drag a {0} here or click Add in the catalog', singular)}
                  </p>
                </div>
              )}
            </li>
          );
        })}
      </ul>
    </section>
  );
}
