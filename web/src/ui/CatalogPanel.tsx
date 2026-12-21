import { useRef } from 'react';
import type { DragEvent, KeyboardEvent } from 'react';
import { partsForSlot } from '../domain/catalog';
import { SLOTS } from '../domain/types';
import { useI18n } from '../i18n';
import type { Build, Catalog, Part, Slot } from '../domain/types';
import {
  DRAG_MIME,
  SLOT_LABELS,
  SLOT_SINGULAR,
  formatMass,
  formatSpecs,
  partQuantity,
  serializeDragPayload,
} from './format';

export type CatalogFilter = Slot | 'all';

interface CatalogPanelProps {
  catalog: Catalog;
  build: Build;
  activeFilter: CatalogFilter;
  onFilterChange: (filter: CatalogFilter) => void;
  onAdd: (slot: Slot, partId: string) => void;
  onReplace: (slot: Slot, partId: string) => void;
  onDragStartPart: (slot: Slot) => void;
  onDragEndPart: () => void;
}

const FILTER_OPTIONS: readonly CatalogFilter[] = ['all', ...SLOTS];

export function CatalogPanel({
  catalog,
  build,
  activeFilter,
  onFilterChange,
  onAdd,
  onReplace,
  onDragStartPart,
  onDragEndPart,
}: CatalogPanelProps) {
  const tabRefs = useRef<Partial<Record<CatalogFilter, HTMLButtonElement | null>>>({});
  const i18n = useI18n();
  const { t } = i18n;

  const visibleParts: Part[] =
    activeFilter === 'all' ? catalog.parts : partsForSlot(catalog, activeFilter);

  const countFor = (filter: CatalogFilter): number =>
    filter === 'all' ? catalog.parts.length : partsForSlot(catalog, filter).length;

  const handleTabKeyDown = (event: KeyboardEvent<HTMLButtonElement>, index: number) => {
    // The next tab is on the left when the page runs from right to left.
    const [nextKey, previousKey] =
      i18n.dir === 'rtl' ? ['ArrowLeft', 'ArrowRight'] : ['ArrowRight', 'ArrowLeft'];
    let nextIndex: number | null = null;
    if (event.key === nextKey) nextIndex = (index + 1) % FILTER_OPTIONS.length;
    else if (event.key === previousKey)
      nextIndex = (index - 1 + FILTER_OPTIONS.length) % FILTER_OPTIONS.length;
    else if (event.key === 'Home') nextIndex = 0;
    else if (event.key === 'End') nextIndex = FILTER_OPTIONS.length - 1;

    if (nextIndex === null) return;
    event.preventDefault();
    const nextFilter = FILTER_OPTIONS[nextIndex];
    onFilterChange(nextFilter);
    tabRefs.current[nextFilter]?.focus();
  };

  const handleDragStart = (event: DragEvent<HTMLElement>, part: Part) => {
    const payload = serializeDragPayload(part);
    event.dataTransfer.setData(DRAG_MIME, payload);
    event.dataTransfer.setData('text/plain', payload);
    event.dataTransfer.effectAllowed = 'copy';
    onDragStartPart(part.slot);
  };

  return (
    <section className="panel catalog-panel" aria-labelledby="catalog-heading">
      <div className="panel-header">
        <h2 id="catalog-heading">{t('Parts Catalog')}</h2>
        <span className="panel-meta">{t('{0} total', catalog.parts.length)}</span>
      </div>

      <div className="catalog-tabs" role="tablist" aria-label={t('Filter parts by slot')}>
        {FILTER_OPTIONS.map((filter, index) => {
          const isActive = activeFilter === filter;
          const label = t(filter === 'all' ? 'All' : SLOT_LABELS[filter]);
          const count = countFor(filter);
          return (
            <button
              key={filter}
              ref={(el) => {
                tabRefs.current[filter] = el;
              }}
              id={`catalog-tab-${filter}`}
              type="button"
              role="tab"
              aria-selected={isActive}
              aria-controls="catalog-parts-panel"
              tabIndex={isActive ? 0 : -1}
              className={`catalog-tab${isActive ? ' is-active' : ''}`}
              onClick={() => onFilterChange(filter)}
              onKeyDown={(event) => handleTabKeyDown(event, index)}
            >
              <span>{label}</span>
              <span className="tab-count">{count}</span>
            </button>
          );
        })}
      </div>

      <div
        id="catalog-parts-panel"
        role="tabpanel"
        aria-labelledby={`catalog-tab-${activeFilter}`}
        className="catalog-list-wrap"
      >
        {catalog.parts.length === 0 ? (
          <p className="empty-state">{t('No parts in the catalog yet.')}</p>
        ) : visibleParts.length === 0 ? (
          <p className="empty-state">
            {t('No {0} parts in the catalog yet.', t(SLOT_SINGULAR[activeFilter as Slot]))}
          </p>
        ) : (
          <ul className="catalog-list" aria-label={t('Available parts')}>
            {visibleParts.map((part) => {
              const currentId = build[part.slot];
              const isSelected = currentId === part.id;
              const isOccupied = Boolean(currentId) && !isSelected;
              const specs = formatSpecs(i18n, part);
              const singular = t(SLOT_SINGULAR[part.slot]);
              const qty = partQuantity(part);

              return (
                <li key={part.id} className="part-card-item">
                  <article
                    className={`part-card${isSelected ? ' is-selected' : ''}`}
                    draggable
                    onDragStart={(event) => handleDragStart(event, part)}
                    onDragEnd={onDragEndPart}
                  >
                    <div className="part-card-top">
                      <div>
                        <span className="part-slot-tag">{t(SLOT_LABELS[part.slot])}</span>
                        <h3 className="part-name"><bdi>{part.name}</bdi></h3>
                        <p className="part-manufacturer"><bdi>{part.manufacturer}</bdi></p>
                      </div>
                      <span className="part-mass">{formatMass(i18n, part.massG, qty)}</span>
                    </div>

                    {specs.length > 0 && (
                      <ul className="part-specs" aria-label={t('Key specifications')}>
                        {specs.map((spec) => (
                          <li key={spec} className="part-spec">
                            {spec}
                          </li>
                        ))}
                      </ul>
                    )}

                    <div className="part-card-footer">
                      <span className="drag-hint" aria-hidden="true">
                        {t('Drag to {0}', t(SLOT_LABELS[part.slot]))}
                      </span>
                      <button
                        type="button"
                        className={`btn btn-sm ${isSelected ? 'btn-muted' : isOccupied ? 'btn-secondary' : 'btn-primary'}`}
                        disabled={isSelected}
                        aria-label={
                          isSelected
                            ? t('{0} is already added', part.name)
                            : isOccupied
                              ? t('Replace {0} with {1}', singular, part.name)
                              : t('Add {0}', part.name)
                        }
                        onClick={() =>
                          isOccupied ? onReplace(part.slot, part.id) : onAdd(part.slot, part.id)
                        }
                      >
                        {t(isSelected ? 'Added' : isOccupied ? 'Replace' : 'Add')}
                      </button>
                    </div>
                  </article>
                </li>
              );
            })}
          </ul>
        )}
      </div>
    </section>
  );
}
