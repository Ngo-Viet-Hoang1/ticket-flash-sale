export interface SectionBlock {
  label: string;
  x: number;
  y: number;
  size: number;
}

const block = (label: string, x: number, y: number, size = 48): SectionBlock => ({
  label,
  x,
  y,
  size,
});

// Uniform 40-section 2-tier square blocks (viewBox 800x500) around 340x200 pitch
export const SECTION_BLOCKS: Record<string, SectionBlock> = {
  "Stand A - Block A101": block("A101", 236, 97),
  "Stand A - Block A102": block("A102", 292, 97),
  "VIP-A103": block("VIP3", 348, 97),
  "VIP-A104": block("VIP4", 404, 97),
  "Stand A - Block A105": block("A105", 460, 97),
  "Stand A - Block A106": block("A106", 516, 97),

  "Stand A - Block A201": block("A201", 236, 41),
  "Stand A - Block A202": block("A202", 292, 41),
  "Stand A - Block A203": block("A203", 348, 41),
  "Stand A - Block A204": block("A204", 404, 41),
  "Stand A - Block A205": block("A205", 460, 41),
  "Stand A - Block A206": block("A206", 516, 41),

  "Stand B - Block B101": block("B101", 236, 355),
  "Stand B - Block B102": block("B102", 292, 355),
  "Stand B - Block B103": block("B103", 348, 355),
  "Stand B - Block B104": block("B104", 404, 355),
  "Stand B - Block B105": block("B105", 460, 355),
  "Stand B - Block B106": block("B106", 516, 355),

  "Stand B - Block B201": block("B201", 236, 411),
  "Stand B - Block B202": block("B202", 292, 411),
  "Stand B - Block B203": block("B203", 348, 411),
  "Stand B - Block B204": block("B204", 404, 411),
  "Stand B - Block B205": block("B205", 460, 411),
  "Stand B - Block B206": block("B206", 516, 411),

  "Stand C - Block C101": block("C101", 172, 170),
  "Stand C - Block C102": block("C102", 172, 226),
  "Stand C - Block C103": block("C103", 172, 282),
  "Stand C - Block C201": block("C201", 116, 170),
  "Stand C - Block C202": block("C202", 116, 226),
  "Stand C - Block C203": block("C203", 116, 282),

  "Stand D - Block D101": block("D101", 580, 170),
  "Stand D - Block D102": block("D102", 580, 226),
  "Stand D - Block D103": block("D103", 580, 282),
  "Stand D - Block D201": block("D201", 636, 170),
  "Stand D - Block D202": block("D202", 636, 226),
  "Stand D - Block D203": block("D203", 636, 282),

  "Corner A-C (North-West)": block("A-C", 176, 101, 42),
  "Corner A-D (North-East)": block("A-D", 582, 101, 42),
  "Corner B-C (South-West)": block("B-C", 176, 357, 42),
  "Corner B-D (South-East)": block("B-D", 582, 357, 42),
};

export type StadiumZone = "NW" | "N" | "NE" | "W" | "E" | "SW" | "S" | "SE";

export interface SectionPlacement {
  zone: StadiumZone;
  label: string;
}

const ZONE_RULES: [string, StadiumZone, string][] = [
  ["Corner A-C", "NW", "North-West Corner • Facing South-East"],
  ["Corner A-D", "NE", "North-East Corner • Facing South-West"],
  ["Corner B-C", "SW", "South-West Corner • Facing North-East"],
  ["Corner B-D", "SE", "South-East Corner • Facing North-West"],
  ["Stand C", "W", "West Stand • Facing East"],
  ["Stand D", "E", "East Stand • Facing West"],
  ["Stand B", "S", "South Stand • Facing North"],
];

export function getSectionPlacement(sectionName: string): SectionPlacement {
  const match = ZONE_RULES.find(([key]) => sectionName.includes(key));
  return match
    ? { zone: match[1], label: match[2] }
    : { zone: "N", label: "North Stand • Facing South" };
}
