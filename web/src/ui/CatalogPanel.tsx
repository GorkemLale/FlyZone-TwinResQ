import { useRef } from 'react';
import type { DragEvent, KeyboardEvent } from 'react';
import { partsForSlot } from '../domain/catalog';
import { SLOTS } from '../domain/types';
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

  const visibleParts: Part[] =
    activeFilter === 'all' ? catalog.parts : partsForSlot(catalog, activeFilter);

  const countFor = (filter: CatalogFilter): number =>
    filter === 'all' ? catalog.parts.length : partsForSlot(catalog, filter).length;

  const handleTabKeyDown = (event: KeyboardEvent<HTMLButtonElement>, index: number) => {
    let nextIndex: number | null = null;
    if (event.key === 'ArrowRight') nextIndex = (index + 1) % FILTER_OPTIONS.length;
    else if (event.key === 'ArrowLeft')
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
        <h2 id="catalog-heading">Parts Catalog</h2>
        <span className="panel-meta">{catalog.parts.length} total</span>
      </div>

      <div className="catalog-tabs" role="tablist" aria-label="Filter parts by slot">
        {FILTER_OPTIONS.map((filter, index) => {
          const isActive = activeFilter === filter;
          const label = filter === 'all' ? 'All' : SLOT_LABELS[filter];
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
          <p className="empty-state">No parts in the catalog yet.</p>
        ) : visibleParts.length === 0 ? (
          <p className="empty-state">
            No {SLOT_SINGULAR[activeFilter as Slot]} parts in the catalog yet.
          </p>
        ) : (
          <ul className="catalog-list" aria-label="Available parts">
            {visibleParts.map((part) => {
              const currentId = build[part.slot];
              const isSelected = currentId === part.id;
              const isOccupied = Boolean(currentId) && !isSelected;
              const specs = formatSpecs(part);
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
                        <span className="part-slot-tag">{SLOT_LABELS[part.slot]}</span>
                        <h3 className="part-name">{part.name}</h3>
                        <p className="part-manufacturer">{part.manufacturer}</p>
                      </div>
                      <span className="part-mass">{formatMass(part.massG, qty)}</span>
                    </div>

                    {specs.length > 0 && (
                      <ul className="part-specs" aria-label="Key specifications">
                        {specs.map((spec) => (
                          <li key={spec} className="part-spec">
                            {spec}
                          </li>
                        ))}
                      </ul>
                    )}

                    <div className="part-card-footer">
                      <span className="drag-hint" aria-hidden="true">
                        Drag to {SLOT_LABELS[part.slot]}
                      </span>
                      <button
                        type="button"
                        className={`btn btn-sm ${isSelected ? 'btn-muted' : isOccupied ? 'btn-secondary' : 'btn-primary'}`}
                        disabled={isSelected}
                        aria-label={
                          isSelected
                            ? `${part.name} is already added`
                            : isOccupied
                              ? `Replace ${SLOT_SINGULAR[part.slot]} with ${part.name}`
                              : `Add ${part.name}`
                        }
                        onClick={() =>
                          isOccupied ? onReplace(part.slot, part.id) : onAdd(part.slot, part.id)
                        }
                      >
                        {isSelected ? 'Added' : isOccupied ? 'Replace' : 'Add'}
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
