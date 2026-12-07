import { AegovToast } from '@aegov/designsystem-react'
import { ErrorIcon, SuccessIcon } from '@dsp/ui'
import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { ToastContext, type ToastApi } from './toast'

interface Message {
  id: number
  text: string
  variant: 'success' | 'error'
}

/**
 * aegov-toast moves itself into a body-level stacking container when shown. It is therefore wrapped in a
 * React-owned element: React only ever removes the wrapper (removing the relocated toast directly threw
 * "removeChild: not a child of this node"), and the relocated toast is cleaned up on unmount.
 */
function ToastItem({ message, onClose }: { message: Message; onClose: () => void }) {
  const ref = useRef<HTMLAegovToastElement>(null)
  const wrapper = useRef<HTMLDivElement>(null)
  useEffect(() => {
    const el = ref.current
    const box = wrapper.current
    void el?.show()
    return () => {
      // Only on a real unmount (wrapper already detached), not on StrictMode's simulated one.
      if (el && box && !box.isConnected && !box.contains(el)) el.remove()
    }
  }, [])
  return (
    <div ref={wrapper}>
      <AegovToast ref={ref} variant={message.variant} duration={5000} position="bottom-center" onAegovToastClose={onClose}>
        <span slot="icon">{message.variant === 'success' ? <SuccessIcon className="size-5" /> : <ErrorIcon className="size-5" />}</span>
        {message.text}
      </AegovToast>
    </div>
  )
}

/** Hosts AEGOV toasts for successful actions (submitted, paid, saved, published...). */
export function Toaster({ children }: { children: ReactNode }) {
  const [messages, setMessages] = useState<Message[]>([])
  const nextId = useRef(1)
  const push = useCallback((text: string, variant: Message['variant']) => setMessages((m) => [...m, { id: nextId.current++, text, variant }]), [])
  const api = useMemo<ToastApi>(() => ({ success: (t) => push(t, 'success'), error: (t) => push(t, 'error') }), [push])
  return (
    <ToastContext.Provider value={api}>
      {children}
      <div aria-live="polite">
        {messages.map((m) => (
          <ToastItem key={m.id} message={m} onClose={() => setMessages((all) => all.filter((x) => x.id !== m.id))} />
        ))}
      </div>
    </ToastContext.Provider>
  )
}
