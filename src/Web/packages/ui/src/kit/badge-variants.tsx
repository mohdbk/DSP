import { cva } from "class-variance-authority"

export const badgeVariants = cva(
  "inline-flex w-fit shrink-0 items-center justify-center gap-1 overflow-hidden rounded-full border border-transparent px-2 py-0.5 text-xs font-medium whitespace-nowrap transition-[color,box-shadow] focus-visible:border-ring focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 focus-visible:ring-offset-background aria-invalid:border-destructive aria-invalid:ring-destructive/20 dark:aria-invalid:ring-destructive/40 [&>svg]:pointer-events-none [&>svg]:size-3",
  {
    variants: {
      variant: {
        default: "bg-primary text-primary-foreground [a&]:hover:bg-primary/90",
        secondary:
          "bg-secondary text-secondary-foreground [a&]:hover:bg-secondary/90",
        destructive:
          "bg-destructive text-destructive-foreground focus-visible:ring-destructive/20 dark:focus-visible:ring-destructive/40 [a&]:hover:bg-destructive/90",
        outline:
          "border-border text-foreground [a&]:hover:bg-accent [a&]:hover:text-accent-foreground",
        ghost: "[a&]:hover:bg-accent [a&]:hover:text-accent-foreground",
        link: "text-primary underline-offset-4 [a&]:hover:underline",
        success: "border-success/30 bg-success/10 text-success dark:bg-success/15",
        warning: "border-warning/30 bg-warning/10 text-warning",
        info: "border-info/30 bg-info/10 text-info",
        /* AEGOV palette tones for statuses (always paired with text) */
        techblue: "border-techblue-200 bg-techblue-50 text-techblue-700 dark:border-techblue-400/30 dark:bg-techblue-400/15 dark:text-techblue-200",
        gold: "border-aegold-200 bg-aegold-50 text-aegold-800 dark:border-aegold-400/30 dark:bg-aegold-400/15 dark:text-aegold-200",
        seablue: "border-seablue-200 bg-seablue-50 text-seablue-800 dark:border-seablue-400/30 dark:bg-seablue-400/15 dark:text-seablue-200",
        purple: "border-purple-200 bg-purple-50 text-purple-700 dark:border-purple-400/30 dark:bg-purple-400/15 dark:text-purple-200",
        green: "border-aegreen-200 bg-aegreen-50 text-aegreen-800 dark:border-aegreen-400/30 dark:bg-aegreen-400/15 dark:text-aegreen-200",
        red: "border-aered-200 bg-aered-50 text-aered-700 dark:border-aered-400/30 dark:bg-aered-400/15 dark:text-aered-200",
        camel: "border-camel-200 bg-camel-50 text-camel-800 dark:border-camel-400/30 dark:bg-camel-400/15 dark:text-camel-200",
        slate: "border-slate-200 bg-slate-50 text-slate-700 dark:border-slate-400/30 dark:bg-slate-400/15 dark:text-slate-200",
      },
    },
    defaultVariants: {
      variant: "default",
    },
  }
)
