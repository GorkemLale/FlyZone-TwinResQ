import { QUAD_MOTOR_COUNT, REQUIRED_SLOTS, SLOTS } from '../domain/types';
import type { Finding, Part, Severity, Slot } from '../domain/types';
import type { Key, Translator } from '../i18n';

// Labels are English keys; components show them through `i18n.t`, which translates them.
export const SLOT_LABELS: Record<Slot, Key> = {
  frame: 'Frame',
  motor: 'Motors',
  esc: 'ESC',
  propeller: 'Propellers',
  battery: 'Battery',
  flightController: 'Flight Controller',
  powerBoard: 'Power Board',
  camera: 'Camera / VTX',
  receiver: 'Receiver',
  companionComputer: 'Companion Computer',
  gnss: 'GNSS / GPS',
  gimbalCamera: 'Gimbal Camera',
  lidar: 'LiDAR',
};

export const SLOT_SINGULAR: Record<Slot, Key> = {
  frame: 'frame',
  motor: 'motor',
  esc: 'ESC',
  propeller: 'propeller',
  battery: 'battery',
  flightController: 'flight controller',
  powerBoard: 'power board',
  camera: 'camera / VTX',
  receiver: 'receiver',
  companionComputer: 'companion computer',
  gnss: 'GNSS module',
  gimbalCamera: 'gimbal camera',
  lidar: 'LiDAR',
};

export const SEVERITY_LABELS: Record<Severity, Key> = {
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

export function formatMass(i18n: Translator, massG: number | null, quantity = 1): string {
  if (massG === null) return i18n.t('Mass unknown');
  const rounded = i18n.grouped(Math.round(massG));
  return quantity > 1 ? i18n.t('{0} g ×{1}', rounded, quantity) : i18n.t('{0} g', rounded);
}

function formatCellsRange(i18n: Translator, min: number | null, max: number | null): string {
  if (min === null || max === null) return i18n.t('Cells —');
  return i18n.isolate(min === max ? `${min}S` : `${min}–${max}S`);
}

/** "fovDeg: 360x59" in English; the other languages name the spec. Free-text values stay as the catalog has them. */
function formatSpecEntry(i18n: Translator, key: string, value: unknown): string {
  // Firmware versions and similar maps: "PX4 1.14, ArduPilot 4.3".
  const text = typeof value === 'number' ? i18n.plain(value)
    : typeof value === 'object' && value !== null && !Array.isArray(value)
      ? Object.entries(value).map(([name, version]) => `${name} ${String(version)}`).join(', ')
      : String(value);
  return `${i18n.spec(key)}: ${i18n.isolate(text)}`;
}

export function formatSpecs(i18n: Translator, part: Part): string[] {
  const { plain, grouped, isolate } = i18n;
  switch (part.slot) {
    case 'frame':
      return [
        part.specs.wheelbaseMm !== null ? i18n.t('{0} mm', plain(part.specs.wheelbaseMm)) : i18n.t('Wheelbase —'),
        part.specs.maxPropIn !== null ? i18n.t('Max prop {0}"', part.specs.maxPropIn) : i18n.t('Max prop —'),
      ];
    case 'motor':
      return [
        part.specs.kv !== null ? isolate(`${plain(part.specs.kv)} KV`) : 'KV —',
        formatCellsRange(i18n, part.specs.minCells, part.specs.maxCells),
        part.specs.maxThrustG !== null ? i18n.t('{0} g thrust', grouped(part.specs.maxThrustG)) : i18n.t('Thrust —'),
      ];
    case 'esc':
      return [
        part.specs.continuousCurrentA !== null ? isolate(`${plain(part.specs.continuousCurrentA)} A`) : i18n.t('Current —'),
        formatCellsRange(i18n, part.specs.minCells, part.specs.maxCells),
        part.specs.channels === 4 ? i18n.t('4-in-1') : i18n.t('Single (×{0})', QUAD_MOTOR_COUNT),
      ];
    case 'propeller': {
      const { diameterIn, pitchIn, blades } = part.specs;
      const size =
        diameterIn !== null && pitchIn !== null
          ? isolate(`${plain(diameterIn)}×${plain(pitchIn)}"`)
          : diameterIn !== null
            ? isolate(`${plain(diameterIn)}"`)
            : i18n.t('Size —');
      return [size, blades !== null ? i18n.t('{0}-blade', blades) : i18n.t('Blades —')];
    }
    case 'battery':
      return [
        part.specs.cells !== null ? isolate(`${part.specs.cells}S`) : i18n.t('Cells —'),
        part.specs.capacityMah !== null ? isolate(`${grouped(part.specs.capacityMah)} mAh`) : i18n.t('Capacity —'),
        part.specs.chemistry ?? i18n.t('Chemistry —'),
      ];
    case 'flightController':
      return [
        part.specs.firmware.length > 0 ? isolate(part.specs.firmware.join(' / ')) : i18n.t('Firmware —'),
        part.specs.escProtocols.length > 0 ? isolate(part.specs.escProtocols.join(', ')) : i18n.t('Protocols —'),
      ];
    case 'powerBoard': {
      const { escOutputs, continuousCurrentA, minCells, maxCells, fcPower } = part.specs;
      const module = fcPower.includes('digitalPowerModule') ? [i18n.t('Digital power module')]
        : fcPower.includes('analogPowerModule') ? [i18n.t('Analog power module')] : [];
      return [
        escOutputs !== null ? i18n.t('{0} ESC outputs', escOutputs) : i18n.t('ESC outputs —'),
        continuousCurrentA !== null ? isolate(`${plain(continuousCurrentA)} A`) : i18n.t('Current —'),
        formatCellsRange(i18n, minCells, maxCells),
        ...module,
      ];
    }
    case 'companionComputer':
    case 'gnss':
    case 'gimbalCamera':
    case 'lidar':
      return [
        formatWatts(i18n, part.specs.powerW),
        ...Object.entries(part.specs)
          .filter(([key, value]) => key !== 'powerW' && value !== null && value !== undefined && value !== '')
          .slice(0, 2)
          .map(([key, value]) => formatSpecEntry(i18n, key, value)),
      ];
    case 'camera':
    case 'receiver':
      return Object.entries(part.specs)
        .filter(([, value]) => value !== null && value !== undefined && value !== '')
        .slice(0, 3)
        .map(([key, value]) => formatSpecEntry(i18n, key, value));
  }
}

export function formatGrams(i18n: Translator, value: number | null): string {
  if (value === null) return '—';
  return i18n.t('{0} g', i18n.grouped(Math.round(value)));
}

export function formatRatio(i18n: Translator, value: number | null): string {
  if (value === null) return '—';
  return i18n.isolate(`${i18n.fixed(value, 2)}:1`);
}

export function formatPercent(i18n: Translator, value: number | null): string {
  if (value === null) return '—';
  return i18n.t('{0}%', Math.round(value * 100));
}

export function formatWatts(i18n: Translator, value: number | null): string {
  if (value === null) return i18n.t('Power —');
  return i18n.isolate(`${i18n.plain(Number(value.toFixed(1)))} W`);
}

export function formatMinutes(i18n: Translator, value: number | null): string {
  if (value === null) return '—';
  return i18n.t('{0} min', i18n.fixed(value, 1));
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
