import { QUAD_MOTOR_COUNT, REQUIRED_SLOTS, SLOTS } from '../domain/types';
import type { Finding, Part, Severity, Slot } from '../domain/types';

export const SLOT_LABELS: Record<Slot, string> = {
  frame: 'Frame',
  motor: 'Motors',
  esc: 'ESC',
  propeller: 'Propellers',
  battery: 'Battery',
  flightController: 'Flight Controller',
  camera: 'Camera / VTX',
  receiver: 'Receiver',
  companionComputer: 'Companion Computer',
  gnss: 'GNSS / GPS',
  gimbalCamera: 'Gimbal Camera',
  lidar: 'LiDAR',
};

export const SLOT_SINGULAR: Record<Slot, string> = {
  frame: 'frame',
  motor: 'motor',
  esc: 'ESC',
  propeller: 'propeller',
  battery: 'battery',
  flightController: 'flight controller',
  camera: 'camera / VTX',
  receiver: 'receiver',
  companionComputer: 'companion computer',
  gnss: 'GNSS module',
  gimbalCamera: 'gimbal camera',
  lidar: 'LiDAR',
};

export const SEVERITY_LABELS: Record<Severity, string> = {
  error: 'Error',
  warning: 'Warning',
  info: 'Info',
};

export const SEVERITY_RANK: Record<Severity, number> = {
  error: 0,
  warning: 1,
  info: 2,
};

export function isRequiredSlot(slot: Slot): boolean {
  return REQUIRED_SLOTS.includes(slot);
}

export function partQuantity(part: Part): number {
  if (part.slot === 'esc') return QUAD_MOTOR_COUNT / part.specs.channels;
  return part.slot === 'motor' || part.slot === 'propeller' ? QUAD_MOTOR_COUNT : 1;
}

export function slotQuantityHint(slot: Slot): string | null {
  return slot === 'motor' || slot === 'propeller' ? `×${QUAD_MOTOR_COUNT}` : null;
}

export function formatMass(massG: number | null, quantity = 1): string {
  if (massG === null) return 'Mass unknown';
  const rounded = Math.round(massG).toLocaleString('en-US');
  return quantity > 1 ? `${rounded} g ×${quantity}` : `${rounded} g`;
}

function formatCellsRange(min: number | null, max: number | null): string {
  if (min === null || max === null) return 'Cells —';
  return min === max ? `${min}S` : `${min}–${max}S`;
}

export function formatSpecs(part: Part): string[] {
  switch (part.slot) {
    case 'frame':
      return [
        part.specs.wheelbaseMm !== null ? `${part.specs.wheelbaseMm} mm` : 'Wheelbase —',
        part.specs.maxPropIn !== null ? `Max prop ${part.specs.maxPropIn}"` : 'Max prop —',
      ];
    case 'motor':
      return [
        part.specs.kv !== null ? `${part.specs.kv} KV` : 'KV —',
        formatCellsRange(part.specs.minCells, part.specs.maxCells),
        part.specs.maxThrustG !== null ? `${part.specs.maxThrustG.toLocaleString('en-US')} g thrust` : 'Thrust —',
      ];
    case 'esc':
      return [
        part.specs.continuousCurrentA !== null ? `${part.specs.continuousCurrentA} A` : 'Current —',
        formatCellsRange(part.specs.minCells, part.specs.maxCells),
        part.specs.channels === 4 ? '4-in-1' : `Single (×${QUAD_MOTOR_COUNT})`,
      ];
    case 'propeller': {
      const { diameterIn, pitchIn, blades } = part.specs;
      const size =
        diameterIn !== null && pitchIn !== null
          ? `${diameterIn}×${pitchIn}"`
          : diameterIn !== null
            ? `${diameterIn}"`
            : 'Size —';
      return [size, blades !== null ? `${blades}-blade` : 'Blades —'];
    }
    case 'battery':
      return [
        part.specs.cells !== null ? `${part.specs.cells}S` : 'Cells —',
        part.specs.capacityMah !== null ? `${part.specs.capacityMah.toLocaleString('en-US')} mAh` : 'Capacity —',
        part.specs.chemistry ?? 'Chemistry —',
      ];
    case 'flightController':
      return [
        part.specs.firmware.length > 0 ? part.specs.firmware.join(' / ') : 'Firmware —',
        part.specs.escProtocols.length > 0 ? part.specs.escProtocols.join(', ') : 'Protocols —',
      ];
    case 'companionComputer':
    case 'gnss':
    case 'gimbalCamera':
    case 'lidar':
      return [
        formatWatts(part.specs.powerW),
        ...Object.entries(part.specs)
          .filter(([key, value]) => key !== 'powerW' && value !== null && value !== undefined && value !== '')
          .slice(0, 2)
          .map(([key, value]) => `${key}: ${String(value)}`),
      ];
    case 'camera':
    case 'receiver':
      return Object.entries(part.specs)
        .filter(([, value]) => value !== null && value !== undefined && value !== '')
        .slice(0, 3)
        .map(([key, value]) => `${key}: ${String(value)}`);
  }
}

export function formatGrams(value: number | null): string {
  if (value === null) return '—';
  return `${Math.round(value).toLocaleString('en-US')} g`;
}

export function formatRatio(value: number | null): string {
  if (value === null) return '—';
  return `${value.toFixed(2)}:1`;
}

export function formatPercent(value: number | null): string {
  if (value === null) return '—';
  return `${Math.round(value * 100)}%`;
}

export function formatWatts(value: number | null): string {
  if (value === null) return 'Power —';
  return `${Number(value.toFixed(1))} W`;
}

export function formatMinutes(value: number | null): string {
  if (value === null) return '—';
  return `${value.toFixed(1)} min`;
}

export function findingKey(finding: Finding, index: number): string {
  return `${finding.ruleId}:${finding.slots.join(',')}:${finding.partIds.join(',')}:${index}`;
}

export function uniqueSlots(slots: Slot[]): Slot[] {
  return Array.from(new Set(slots));
}

export const DRAG_MIME = 'application/x-flyzone-part';

export interface DragPayload {
  partId: string;
  slot: Slot;
}

export function serializeDragPayload(part: Part): string {
  return JSON.stringify({ partId: part.id, slot: part.slot } satisfies DragPayload);
}

export function parseDragPayload(raw: string): DragPayload | null {
  if (!raw) return null;
  try {
    const parsed: unknown = JSON.parse(raw);
    if (typeof parsed !== 'object' || parsed === null) return null;
    const record = parsed as Record<string, unknown>;
    if (typeof record.partId !== 'string' || typeof record.slot !== 'string') return null;
    if (!(SLOTS as readonly string[]).includes(record.slot)) return null;
    return { partId: record.partId, slot: record.slot as Slot };
  } catch {
    return null;
  }
}
