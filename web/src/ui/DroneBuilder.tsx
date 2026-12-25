import { useMemo, useState } from 'react';
import { AssistantPanel } from '../assistant/AssistantPanel';
import { findPart } from '../domain/catalog';
import { LanguageSwitch, useI18n } from '../i18n';
import type { Catalog, Slot } from '../domain/types';
import { BuildPanel } from './BuildPanel';
import { CatalogPanel } from './CatalogPanel';
import type { CatalogFilter } from './CatalogPanel';
import { FindingsPanel } from './FindingsPanel';
import { MetricsBar } from './MetricsBar';
import { findingKey } from './format';
import { useBuild } from './useBuild';
import './Builder.css';

interface DroneBuilderProps {
  catalog: Catalog;
}

export function DroneBuilder({ catalog }: DroneBuilderProps) {
  const { build, evaluation, add, replace, remove, reset, loadReference } = useBuild(catalog);
  const i18n = useI18n();
  const { t } = i18n;
  const [activeFilter, setActiveFilter] = useState<CatalogFilter>('all');
  const [draggingSlot, setDraggingSlot] = useState<Slot | null>(null);
  const [selectedFindingKey, setSelectedFindingKey] = useState<string | null>(null);

  const hasAnyPart = Object.values(build).some(Boolean);
  const hasReferences = catalog.referenceBuilds.length > 0;

  const highlightedSlots = useMemo<ReadonlySet<Slot>>(() => {
    if (!selectedFindingKey) return new Set();
    const match = evaluation.findings.find(
      (item, index) => findingKey(item, index) === selectedFindingKey,
    );
    return new Set(match ? match.slots : []);
  }, [evaluation.findings, selectedFindingKey]);

  const handleToggleFinding = (key: string) => {
    setSelectedFindingKey((prev) => (prev === key ? null : key));
  };

  // The assistant only suggests catalog ids; put the suggested part into its own slot.
  const handleSuggest = (partId: string) => {
    const part = findPart(catalog, partId);
    if (part) replace(part.slot, part.id);
  };

  const handleReset = () => {
    reset();
    setSelectedFindingKey(null);
  };

  const handleLoadReference = (referenceId: string) => {
    if (!referenceId) return;
    loadReference(referenceId);
    setSelectedFindingKey(null);
  };

  const handleDropPart = (slot: Slot, partId: string) => {
    if (build[slot]) replace(slot, partId);
    else add(slot, partId);
    setDraggingSlot(null);
  };

  return (
    <div className="builder-shell">
      <header className="builder-header">
        <div className="builder-brand">
          <h1>{t('FlyZone Drone Builder')}</h1>
          <p className="builder-subtitle">
            {t('Pick or drag drone parts into each slot to check compatibility and flight estimates live.')}
          </p>
        </div>

        <div className="builder-actions">
          <div className="reference-picker">
            <label className="sr-only" htmlFor="reference-build-select">
              {t('Load reference build')}
            </label>
            <select
              id="reference-build-select"
              className="reference-select"
              value=""
              disabled={!hasReferences}
              onChange={(event) => handleLoadReference(event.target.value)}
            >
              <option value="">{t('Load reference build')}</option>
              {catalog.referenceBuilds.map((ref) => (
                <option key={ref.id} value={ref.id}>
                  {i18n.data(ref.name)}
                </option>
              ))}
            </select>
          </div>
          <button
            type="button"
            className="btn btn-secondary"
            disabled={!hasAnyPart}
            onClick={handleReset}
          >
            {t('Reset')}
          </button>
          <a className="btn btn-secondary" href="/kayit">{t('Learner registration')}</a>
          <a className="btn btn-secondary" href="/panel">{t('Class panel')}</a>
          <LanguageSwitch />
        </div>
      </header>

      <main className="builder-layout">
        <CatalogPanel
          catalog={catalog}
          build={build}
          activeFilter={activeFilter}
          onFilterChange={setActiveFilter}
          onAdd={add}
          onReplace={replace}
          onDragStartPart={setDraggingSlot}
          onDragEndPart={() => setDraggingSlot(null)}
        />

        <BuildPanel
          catalog={catalog}
          build={build}
          findings={evaluation.findings}
          highlightedSlots={highlightedSlots}
          draggingSlot={draggingSlot}
          onDropPart={handleDropPart}
          onRemove={remove}
          onSelectSlot={(slot) => setActiveFilter(slot)}
        />

        <div className="inspector-column">
          <MetricsBar metrics={evaluation.metrics} />
          <FindingsPanel
            findings={evaluation.findings}
            selectedFindingKey={selectedFindingKey}
            onToggleFinding={handleToggleFinding}
          />
          <section className="assistant-slot" aria-label={t('Assistant')}>
            <AssistantPanel
              build={build}
              evaluation={evaluation}
              onSuggest={handleSuggest}
              partName={(id) => findPart(catalog, id)?.name ?? id}
            />
          </section>
        </div>
      </main>
    </div>
  );
}
