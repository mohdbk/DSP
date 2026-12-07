import { CheckCircleIcon, InfoIcon, SpinnerGapIcon, WarningIcon, XCircleIcon } from "@phosphor-icons/react"
import { useDisplaySettings, useLocale } from "@/shared"
import { Toaster as Sonner, type ToasterProps } from "sonner"

/** Sonner toaster themed with the shadcn variables (AEGOV palette); follows the app's light/dark setting and direction. */
const Toaster = ({ ...props }: ToasterProps) => {
  const [settings] = useDisplaySettings()
  const { dir } = useLocale()
  const theme: ToasterProps["theme"] = settings.theme === "auto" ? "system" : settings.theme

  return (
    <Sonner
      theme={theme}
      dir={dir}
      position={dir === "rtl" ? "bottom-left" : "bottom-right"}
      className="toaster group"
      icons={{
        success: <CheckCircleIcon className="size-4 text-success" />,
        info: <InfoIcon className="size-4 text-info" />,
        warning: <WarningIcon className="size-4 text-warning" />,
        error: <XCircleIcon className="size-4 text-destructive" />,
        loading: <SpinnerGapIcon className="size-4 motion-safe:animate-spin" />,
      }}
      {...props}
    />
  )
}

export { Toaster }
