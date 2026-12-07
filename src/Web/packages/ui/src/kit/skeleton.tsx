import { cn } from "./utils"

function Skeleton({ className, ...props }: React.ComponentProps<"div">) {
  return (
    <div
      data-slot="skeleton"
      className={cn("rounded-md bg-foreground/10 motion-safe:animate-pulse", className)}
      {...props}
    />
  )
}

export { Skeleton }
