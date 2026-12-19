// Types for the shared parts catalog (data/parts/catalog.schema.json) and for
// the rules engine contract. Keep in sync with the schema; a test validates both.

export const SLOTS = [
  'frame',
  'motor',
  'esc',
  'propeller',
  'battery',
  'flightController',
  'camera',
  'receiver',
  'companionComputer',
  'gnss',
  'gimbalCamera',
  'lidar',
] as const;

export type Slot = (typeof SLOTS)[number];

/** Slots a build needs before it can fly. Every other slot is optional. */
export const REQUIRED_SLOTS: readonly Slot[] = [
  'frame',
  'motor',
  'esc',
  'propeller',
  'battery',
  'flightController',
];

/** Optional mission parts. The rules engine only adds their mass and power draw. */
export const MISSION_SLOTS = ['companionComputer', 'gnss', 'gimbalCamera', 'lidar'] as const;

export type MissionSlot = (typeof MISSION_SLOTS)[number];

/** Units of a slot's part on a quadcopter (motors and propellers come four at a time). */
export const QUAD_MOTOR_COUNT = 4;

export type EscProtocol =
  | 'PWM'
  | 'Oneshot125'
  | 'Multishot'
  | 'DShot150'
  | 'DShot300'
  | 'DShot600'
  | 'DShot1200';

export type FirmwareName = 'PX4' | 'ArduPilot' | 'Betaflight' | 'INAV';

/** `null` means "unknown": the rules engine must report it, never guess it. */
export type Maybe<T> = T | null;

export interface FrameSpecs {
  wheelbaseMm: Maybe<number>;
  maxPropIn: Maybe<number>;
}

export interface MotorSpecs {
  kv: Maybe<number>;
  minCells: Maybe<number>;
  maxCells: Maybe<number>;
  maxCurrentA: Maybe<number>;
  /** Max thrust of one motor in grams with its recommended propeller. */
  maxThrustG: Maybe<number>;
  /** Current of one motor at hover, from the manufacturer's thrust table. */
  hoverCurrentA?: Maybe<number>;
}

export interface EscSpecs {
  /** 1 = single ESC (four needed), 4 = 4-in-1 board. */
  channels: 1 | 4;
  continuousCurrentA: Maybe<number>;
  burstCurrentA?: Maybe<number>;
  minCells: Maybe<number>;
  maxCells: Maybe<number>;
  protocols: EscProtocol[];
}

export interface PropellerSpecs {
  diameterIn: Maybe<number>;
  pitchIn: Maybe<number>;
  blades: Maybe<number>;
}

export interface BatterySpecs {
  cells: Maybe<number>;
  capacityMah: Maybe<number>;
  cRating?: Maybe<number>;
  chemistry: Maybe<'LiPo' | 'Li-ion' | 'LiHV'>;
}

export interface FlightControllerSpecs {
  firmware: FirmwareName[];
  escProtocols: EscProtocol[];
  minCells?: Maybe<number>;
  maxCells?: Maybe<number>;
}

export type OptionalSpecs = Record<string, unknown>;

export interface MissionSpecs extends OptionalSpecs {
  /** Power drawn from the flight battery in watts (typical, or the stated maximum; see the part's notes). */
  powerW: Maybe<number>;
}

/** Outer size of one unit in millimetres. A round part gives its diameter as length and width. */
export interface DimensionsMm {
  lengthMm: Maybe<number>;
  widthMm: Maybe<number>;
  heightMm: Maybe<number>;
}

interface PartBase<S extends Slot, Specs> {
  id: string;
  slot: S;
  name: string;
  manufacturer: string;
  /** Playful, original name shown in the Unity game instead of `name`. The web builder keeps the real name. */
  gameName?: string;
  /** Made-up brand of `gameName`. */
  gameBrand?: string;
  /** Mass of one unit in grams. */
  massG: Maybe<number>;
  /** Datasheet or shop page the specs come from. */
  source: string;
  notes?: string;
  specs: Specs;
  dimensionsMm?: DimensionsMm;
  /** Page the dimensions come from, when it is not `source`. */
  dimensionsSource?: string;
}

export type FramePart = PartBase<'frame', FrameSpecs>;
export type MotorPart = PartBase<'motor', MotorSpecs>;
export type EscPart = PartBase<'esc', EscSpecs>;
export type PropellerPart = PartBase<'propeller', PropellerSpecs>;
export type BatteryPart = PartBase<'battery', BatterySpecs>;
export type FlightControllerPart = PartBase<'flightController', FlightControllerSpecs>;
export type CameraPart = PartBase<'camera', OptionalSpecs>;
export type ReceiverPart = PartBase<'receiver', OptionalSpecs>;
export type CompanionComputerPart = PartBase<'companionComputer', MissionSpecs>;
export type GnssPart = PartBase<'gnss', MissionSpecs>;
export type GimbalCameraPart = PartBase<'gimbalCamera', MissionSpecs>;
export type LidarPart = PartBase<'lidar', MissionSpecs>;
export type MissionPart = CompanionComputerPart | GnssPart | GimbalCameraPart | LidarPart;

export type Part =
  | FramePart
  | MotorPart
  | EscPart
  | PropellerPart
  | BatteryPart
  | FlightControllerPart
  | CameraPart
  | ReceiverPart
  | MissionPart;

export type PartOfSlot<S extends Slot> = Extract<Part, { slot: S }>;

/** One part id (or nothing) per slot. Quantities are implied: see QUAD_MOTOR_COUNT and EscSpecs.channels. */
export type Build = Partial<Record<Slot, string | null>>;

export interface ReferenceBuild {
  id: string;
  name: string;
  notes?: string;
  slots: Build;
}

export interface Catalog {
  $schema?: string;
  version: 1;
  parts: Part[];
  referenceBuilds: ReferenceBuild[];
}

// ---- Rules engine contract (implemented in src/rules/) ----

export type Severity = 'error' | 'warning' | 'info';

export interface Finding {
  /** Stable id, e.g. "battery-cells-vs-motor". */
  ruleId: string;
  severity: Severity;
  /** Plain-English message naming the parts involved: `template` filled with `args`. */
  message: string;
  /** The English message with "{0}" / "{1:F2}" placeholders. The UI translates it; the Unity engine uses the same text. */
  template: string;
  /** Placeholder values: part names, lists and numbers. */
  args: (string | number)[];
  slots: Slot[];
  partIds: string[];
}

export interface Metrics {
  /** All-up weight in grams (all parts, with quantities). */
  allUpWeightG: Maybe<number>;
  /** Sum of the motors' max thrust in grams. */
  totalMaxThrustG: Maybe<number>;
  thrustToWeight: Maybe<number>;
  /** Estimated hover throttle, 0..1. */
  hoverThrottle: Maybe<number>;
  /** Estimated hover flight time in minutes, including the mission parts' power draw. */
  flightTimeMin: Maybe<number>;
  /** Power drawn by the mission parts in watts (0 when none is chosen). */
  payloadPowerW: Maybe<number>;
}

export interface Evaluation {
  findings: Finding[];
  metrics: Metrics;
}

export type Evaluate = (build: Build, catalog: Catalog) => Evaluation;
