import '@xyflow/react/dist/style.css'
import { useLocale, type ProcessDefinition, type ProcessIssue, type ProcessStep } from '@/shared'
import { ArrowsClockwiseIcon, CornersInIcon, FlagCheckeredIcon, TimerIcon, MagnifyingGlassMinusIcon, MagnifyingGlassPlusIcon, PlayIcon, WarningCircleIcon, XCircleIcon } from '@phosphor-icons/react'
import { Background, Handle, MarkerType, Position, ReactFlow, ReactFlowProvider, useNodesState, useReactFlow, type Connection, type Edge, type Node, type NodeProps } from '@xyflow/react'
import { createContext, memo, useCallback, useContext, useEffect, useMemo, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { cn } from '@/lib/utils'
import { NODE_H, NODE_W, stepPositions, type Positions } from './canvasLayout'
import { FAILED_PORT, layout, TIMED_OUT_PORT, transitionsOf } from './processModel'
import { portLabel, STEP_META, stepSummary } from './stepMeta'

interface StepNodeData extends Record<string, unknown> {
  step: ProcessStep
  summary: string
  isStart: boolean
  errors: number
  exits: Array<{ port: string; label?: string; connected: boolean }>
}
type StepNode = Node<StepNodeData, 'step'>

/** Labels the node component needs that only the canvas knows. */
const NodeText = createContext<{ type: (t: ProcessStep['type']) => string; start: string; ends: string; connectable: boolean }>({
  type: (t) => t,
  start: 'Start',
  ends: 'Ends',
  connectable: false,
})

const StepCard = memo(function StepCard({ data, selected }: NodeProps<StepNode>) {
  const text = useContext(NodeText)
  const { formatNumber, dir } = useLocale()
  const meta = STEP_META[data.step.type]
  const StepIcon = meta.icon
  const single = data.exits.length === 1 && !data.exits[0].label
  return (
    <div
      className={cn(
        'flex flex-col gap-1 rounded-lg border border-s-4 bg-card p-3 text-start shadow-xs transition-shadow',
        meta.accent,
        selected && 'shadow-md ring-2 ring-primary',
        data.errors > 0 && 'border-destructive/60',
      )}
      style={{ width: NODE_W }}
      // The canvas lays out left to right; the card itself follows the page language (accent edge, text direction).
      dir={dir}
    >
      <Handle type="target" position={Position.Top} id="in" className="studio-handle studio-handle-in" isConnectable={text.connectable} />
      <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
        <StepIcon className="size-4 shrink-0" aria-hidden="true" />
        <span className="truncate">{text.type(data.step.type)}</span>
        {data.isStart && (
          <span className="ms-auto flex items-center gap-0.5 font-semibold text-primary">
            <PlayIcon weight="fill" className="size-3 rtl:-scale-x-100" aria-hidden="true" />
            {text.start}
          </span>
        )}
      </span>
      <span className="line-clamp-2 text-sm font-semibold">{data.summary}</span>
      <span className="flex items-center gap-2 text-xs text-muted-foreground">
        <span className="truncate font-mono" dir="ltr">
          {data.step.id}
        </span>
        {data.errors > 0 && (
          <span className="ms-auto flex shrink-0 items-center gap-0.5 font-semibold text-destructive">
            <WarningCircleIcon weight="bold" className="size-3.5" aria-hidden="true" />
            {formatNumber(data.errors)}
          </span>
        )}
      </span>
      {/* One handle per exit: drag it onto a step to choose where that exit leads. */}
      <div className={cn('mt-1 flex gap-1', single ? 'justify-center' : 'flex-wrap justify-between')}>
        {data.exits.map((exit) => (
          <span
            key={exit.port}
            className={cn(
              'relative flex min-h-5 items-center gap-1 rounded-full border px-2 py-0.5 text-xs',
              exit.connected ? 'bg-muted text-foreground' : 'border-dashed text-muted-foreground',
              exit.port === TIMED_OUT_PORT && 'border-camel-400 text-camel-800',
              exit.port === FAILED_PORT && data.step.type === 'rest' && 'border-destructive/60 text-destructive',
            )}
          >
            {exit.port === TIMED_OUT_PORT && <TimerIcon className="size-3" aria-hidden="true" />}
            {exit.port === FAILED_PORT && data.step.type === 'rest' && <XCircleIcon className="size-3" aria-hidden="true" />}
            {!exit.connected && exit.port !== TIMED_OUT_PORT && !(exit.port === FAILED_PORT && data.step.type === 'rest') && <FlagCheckeredIcon className="size-3" aria-hidden="true" />}
            {exit.label ?? (exit.connected ? '' : text.ends)}
            <Handle type="source" position={Position.Bottom} id={exit.port} className="studio-handle studio-handle-out" isConnectable={text.connectable} />
          </span>
        ))}
      </div>
    </div>
  )
})

const nodeTypes = { step: StepCard }

function ZoomButton({ label, onClick, children }: { label: string; onClick: () => void; children: ReactNode }) {
  return (
    <Tooltip>
      <TooltipTrigger asChild>
        <Button variant="ghost" size="icon-sm" aria-label={label} onClick={onClick}>
          {children}
        </Button>
      </TooltipTrigger>
      <TooltipContent>{label}</TooltipContent>
    </Tooltip>
  )
}

interface FlowDiagramProps {
  process: ProcessDefinition
  issues: ProcessIssue[]
  selected?: string
  onSelect: (id: string) => void
  /** Bump `nonce` to bring a step into view (e.g. after clicking a problem in the list). */
  focus?: { id: string; nonce: number }
  readOnly: boolean
  /** An exit was dragged onto a step. */
  onConnect: (from: string, port: string, to: string) => void
  /** Steps were moved: every step's position, in left-to-right coordinates. */
  onMove: (positions: Positions) => void
  /** Forget saved positions and go back to the automatic layout. */
  onAutoArrange: () => void
  /** Actions shown at the start of the canvas toolbar (zoom controls sit at the end). */
  toolbar?: ReactNode
  className?: string
}

function Canvas({ process, issues, selected, onSelect, focus, readOnly, onConnect, onMove, onAutoArrange, toolbar, className }: FlowDiagramProps) {
  const { t, l, dir } = useLocale()
  const rtl = dir === 'rtl'
  const flow = useReactFlow<StepNode>()
  const manual = process.steps.some((s) => s.position)

  // React Flow has no right-to-left mode: mirror x for display and mirror back when saving (the mapping is its own inverse).
  const mirror = useCallback((p: { x: number; y: number }) => (rtl ? { x: -p.x - NODE_W, y: p.y } : p), [rtl])

  const derived = useMemo<StepNode[]>(() => {
    const positions = stepPositions(process)
    const errorsByStep = new Map<string, number>()
    for (const i of issues) if (i.stepId && i.severity === 'Error') errorsByStep.set(i.stepId, (errorsByStep.get(i.stepId) ?? 0) + 1)
    return process.steps.map((step) => {
      const summary = stepSummary(step, t, l)
      const errors = errorsByStep.get(step.id) ?? 0
      return {
        id: step.id,
        type: 'step' as const,
        position: mirror(positions[step.id]),
        selected: step.id === selected,
        deletable: false,
        ariaLabel: [t(`studio.type.${step.type}`), summary, process.start === step.id ? t('studio.start') : '', errors ? t('studio.errorCount', { count: errors }) : ''].filter(Boolean).join(', '),
        data: {
          step,
          summary,
          isStart: process.start === step.id,
          errors,
          exits: transitionsOf(step).map((x) => ({ port: x.port, label: portLabel(step, x.port, t, l), connected: !!x.target })),
        },
      }
    })
  }, [process, issues, selected, t, l, mirror])

  const [nodes, setNodes, onNodesChange] = useNodesState<StepNode>(derived)
  useEffect(() => setNodes(derived), [derived, setNodes])

  const edges = useMemo<Edge[]>(() => {
    const loops = new Set(layout(process).edges.filter((e) => e.back).map((e) => `${e.from}:${e.port}`))
    return process.steps.flatMap((step) =>
      transitionsOf(step)
        .filter((x) => x.target && process.steps.some((s) => s.id === x.target))
        .map((x) => {
          const id = `${step.id}:${x.port}`
          const highlighted = selected === step.id || selected === x.target
          return {
            id,
            source: step.id,
            sourceHandle: x.port,
            target: x.target!,
            targetHandle: 'in',
            type: 'smoothstep',
            label: portLabel(step, x.port, t, l),
            deletable: false,
            markerEnd: { type: MarkerType.ArrowClosed, width: 18, height: 18 },
            className: cn(loops.has(id) && 'studio-loop', x.port === TIMED_OUT_PORT && 'studio-timeout', highlighted && 'studio-highlight'),
            zIndex: highlighted ? 1 : 0,
          }
        }),
    )
  }, [process, selected, t, l])

  // Bring a step into view on request, keeping the current zoom.
  useEffect(() => {
    if (!focus) return
    const node = flow.getNode(focus.id)
    if (node) void flow.setCenter(node.position.x + NODE_W / 2, node.position.y + NODE_H / 2, { zoom: flow.getZoom(), duration: 300 })
    // eslint-disable-next-line react-hooks/exhaustive-deps -- only when a new focus is requested
  }, [focus?.nonce])

  const valid = useCallback((c: Edge | Connection) => !!c.source && !!c.target && c.source !== c.target, [])
  const arrange = () => {
    onAutoArrange()
    window.setTimeout(() => void flow.fitView({ padding: 0.15, maxZoom: 1, minZoom: 0.9, duration: 300 }), 50)
  }

  return (
    <div className={cn('flex min-h-0 flex-col overflow-hidden rounded-lg border bg-card', className)}>
      <div className="flex flex-wrap items-center justify-between gap-2 border-b px-2 py-1.5">
        <div className="flex flex-wrap items-center gap-1">{toolbar}</div>
        <div className="flex items-center gap-0.5" role="group" aria-label={t('studio.zoom')}>
          {!readOnly && manual && (
            <Button variant="ghost" size="sm" onClick={arrange}>
              <ArrowsClockwiseIcon aria-hidden="true" />
              {t('studio.autoArrange')}
            </Button>
          )}
          <ZoomButton label={t('studio.zoomOut')} onClick={() => void flow.zoomOut({ duration: 200 })}>
            <MagnifyingGlassMinusIcon aria-hidden="true" />
          </ZoomButton>
          <ZoomButton label={t('studio.zoomIn')} onClick={() => void flow.zoomIn({ duration: 200 })}>
            <MagnifyingGlassPlusIcon aria-hidden="true" />
          </ZoomButton>
          <ZoomButton label={t('studio.zoomFit')} onClick={() => void flow.fitView({ padding: 0.15, duration: 300 })}>
            <CornersInIcon aria-hidden="true" />
          </ZoomButton>
        </div>
      </div>

      {/* React Flow positions in absolute pixels; its own container stays LTR and we mirror coordinates for RTL. */}
      <div className="studio-canvas min-h-0 flex-1" role="region" aria-label={t('studio.diagram')} dir="ltr">
        <NodeText.Provider value={{ type: (type) => t(`studio.type.${type}`), start: t('studio.start'), ends: t('studio.ends'), connectable: !readOnly }}>
          <div className="size-full" dir={dir}>
            <ReactFlow<StepNode>
              nodes={nodes}
              edges={edges}
              nodeTypes={nodeTypes}
              onNodesChange={(changes) => {
                // Open the step the user picked (click or Enter). Only user actions produce "select" changes, so clearing
                // the selection from outside (closing the drawer) never re-opens it.
                const picked = process.steps.find((step) => changes.getForNode(step.id).some((c) => c.type === 'select' && c.selected))
                if (picked && picked.id !== selected) onSelect(picked.id)
                onNodesChange(changes)
              }}
              onEdgeClick={(_, edge) => onSelect(edge.source)}
              onConnect={(c) => {
                if (c.source && c.target && c.sourceHandle) onConnect(c.source, c.sourceHandle, c.target)
              }}
              isValidConnection={valid}
              onNodeDragStop={() => {
                // Placing one step by hand freezes the whole diagram, so nothing jumps around afterwards.
                const placed: Positions = {}
                for (const n of flow.getNodes()) placed[n.id] = mirror(n.position)
                onMove(placed)
              }}
              nodesDraggable={!readOnly}
              nodesConnectable={!readOnly}
              edgesReconnectable={false}
              deleteKeyCode={null}
              snapToGrid
              snapGrid={[8, 8]}
              fitView
              fitViewOptions={{ padding: 0.15, maxZoom: 1, minZoom: 0.9 }}
              minZoom={0.25}
              maxZoom={1.75}
              proOptions={{ hideAttribution: true }}
            >
              <Background gap={16} size={1} />
            </ReactFlow>
          </div>
        </NodeText.Provider>
      </div>
    </div>
  )
}

/**
 * The process canvas (React Flow): drag steps to place them, drag an exit's handle onto a step to connect it, click a step
 * or an arrow to edit it. Positions are saved with the process; "Auto-arrange" returns to the automatic layout.
 */
export function FlowDiagram(props: FlowDiagramProps) {
  return (
    <ReactFlowProvider>
      <Canvas {...props} />
    </ReactFlowProvider>
  )
}
