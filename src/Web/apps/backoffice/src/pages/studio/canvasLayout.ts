import type { ProcessDefinition } from '@/shared'
import { layout } from './processModel'

export const NODE_W = 240
export const NODE_H = 110
const GAP_X = 56
const GAP_Y = 80

export type Positions = Record<string, { x: number; y: number }>

/**
 * Where each step is drawn, in left-to-right coordinates: the saved position when the analyst has placed it, otherwise
 * the automatic layered layout (start on top, decisions fanning out below, loops back up).
 */
export function stepPositions(process: ProcessDefinition): Positions {
  const graph = layout(process)
  const perLayer = new Map<number, number>()
  for (const n of graph.nodes) perLayer.set(n.layer, (perLayer.get(n.layer) ?? 0) + 1)
  const auto: Positions = {}
  for (const n of graph.nodes) {
    const offset = ((graph.slots - perLayer.get(n.layer)!) * (NODE_W + GAP_X)) / 2
    auto[n.id] = { x: offset + n.slot * (NODE_W + GAP_X), y: n.layer * (NODE_H + GAP_Y) }
  }
  return Object.fromEntries(process.steps.map((s) => [s.id, s.position ?? auto[s.id] ?? { x: 0, y: 0 }]))
}

/** Where a newly added step goes: below everything, so it never lands on top of another step. */
export function positionForNewStep(process: ProcessDefinition): { x: number; y: number } | undefined {
  if (!process.steps.some((s) => s.position)) return undefined // still automatic
  const positions = Object.values(stepPositions(process))
  return { x: Math.min(...positions.map((p) => p.x)), y: Math.max(...positions.map((p) => p.y)) + NODE_H + GAP_Y }
}
