import rawCatalog from '../../../data/parts/catalog.json';
import type { Catalog, Part, PartOfSlot, Slot } from './types';

/** The shared parts catalog (data/parts/catalog.json). Its shape is enforced by catalog.schema.test.ts. */
export const catalog = rawCatalog as unknown as Catalog;

export function findPart(cat: Catalog, id: string | null | undefined): Part | undefined {
  return id ? cat.parts.find((p) => p.id === id) : undefined;
}

export function partsForSlot<S extends Slot>(cat: Catalog, slot: S): PartOfSlot<S>[] {
  return cat.parts.filter((p): p is PartOfSlot<S> => p.slot === slot);
}
