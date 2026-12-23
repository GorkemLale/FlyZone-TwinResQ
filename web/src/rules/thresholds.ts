// Warn when the ESC has less than 20% extra current capacity.
export const ESC_MARGIN = 0.2;
// Warn below twice the weight and report an error below 1.5 times the weight.
export const THRUST_WARNING = 2;
export const THRUST_ERROR = 1.5;
// Leave 20% of the battery capacity in reserve.
export const USABLE_CAPACITY = 0.8;
// Nominal voltage of one cell by chemistry, used to turn the mission parts' watts into amps.
export const NOMINAL_CELL_VOLTAGE = { LiPo: 3.7, 'Li-ion': 3.6, LiHV: 3.8 } as const;
// Voltage of one full cell by chemistry, for parts that run straight from the battery.
export const FULL_CELL_VOLTAGE = { LiPo: 4.2, 'Li-ion': 4.2, LiHV: 4.35 } as const;
// A part whose input range starts above this cannot run from the 5 V rail, so it takes battery voltage.
export const REGULATED_RAIL_V = 5.5;
