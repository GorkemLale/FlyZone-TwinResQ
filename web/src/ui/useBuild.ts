import { useCallback, useMemo, useState } from 'react';
import type { Build, Catalog, Evaluation, Slot } from '../domain/types';
import { evaluate } from '../rules';

export interface UseBuildResult {
  build: Build;
  evaluation: Evaluation;
  add: (slot: Slot, partId: string) => void;
  replace: (slot: Slot, partId: string) => void;
  remove: (slot: Slot) => void;
  reset: () => void;
  loadReference: (referenceBuildId: string) => void;
}

export function useBuild(catalog: Catalog): UseBuildResult {
  const [build, setBuild] = useState<Build>({});

  const add = useCallback((slot: Slot, partId: string) => {
    setBuild((prev) => ({ ...prev, [slot]: partId }));
  }, []);

  const replace = useCallback((slot: Slot, partId: string) => {
    setBuild((prev) => ({ ...prev, [slot]: partId }));
  }, []);

  const remove = useCallback((slot: Slot) => {
    setBuild((prev) => {
      if (!(slot in prev)) return prev;
      const next = { ...prev };
      delete next[slot];
      return next;
    });
  }, []);

  const reset = useCallback(() => {
    setBuild({});
  }, []);

  const loadReference = useCallback(
    (referenceBuildId: string) => {
      const reference = catalog.referenceBuilds.find((item) => item.id === referenceBuildId);
      if (!reference) return;
      const next: Build = {};
      for (const [slot, partId] of Object.entries(reference.slots) as [Slot, string | null | undefined][]) {
        if (partId) next[slot] = partId;
      }
      setBuild(next);
    },
    [catalog.referenceBuilds],
  );

  const evaluation = useMemo(() => evaluate(build, catalog), [build, catalog]);

  return { build, evaluation, add, replace, remove, reset, loadReference };
}
