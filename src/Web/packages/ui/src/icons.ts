import {
  AirplaneTilt as PAirplaneTilt,
  ArrowClockwise as PArrowClockwise,
  ArrowDown as PArrowDown,
  ArrowLeft as PArrowLeft,
  ArrowRight as PArrowRight,
  ArrowSquareOut as PArrowSquareOut,
  ArrowUUpLeft as PArrowUUpLeft,
  ArrowUp as PArrowUp,
  ArrowUpRight as PArrowUpRight,
  ArrowsLeftRight as PArrowsLeftRight,
  Bell as PBell,
  LockSimple as PLockSimple,
  Gift as PGift,
  Hourglass as PHourglass,
  Megaphone as PMegaphone,
  Star as PStar,
  ChatCircleDots as PChatCircleDots,
  PaperPlaneTilt as PPaperPlaneTilt,
  PencilSimpleLine as PPencilSimpleLine,
  ThumbsDown as PThumbsDown,
  ThumbsUp as PThumbsUp,
  Briefcase as PBriefcase,
  Calculator as PCalculator,
  Copyright as PCopyright,
  Rocket as PRocket,
  Buildings as PBuildings,
  CalendarBlank as PCalendarBlank,
  CaretDown as PCaretDown,
  CaretLeft as PCaretLeft,
  CaretRight as PCaretRight,
  Certificate as PCertificate,
  ChartBar as PChartBar,
  ChartLineUp as PChartLineUp,
  Check as PCheck,
  CheckCircle as PCheckCircle,
  Circle as PCircle,
  ClipboardText as PClipboardText,
  Clock as PClock,
  CloudWarning as PCloudWarning,
  Coins as PCoins,
  Compass as PCompass,
  Confetti as PConfetti,
  Copy as PCopy,
  CreditCard as PCreditCard,
  Database as PDatabase,
  Devices as PDevices,
  DownloadSimple as PDownloadSimple,
  Envelope as PEnvelope,
  Factory as PFactory,
  File as PFile,
  FileArrowUp as PFileArrowUp,
  FileImage as PFileImage,
  FilePdf as PFilePdf,
  FileText as PFileText,
  Fingerprint as PFingerprint,
  FlagBanner as PFlagBanner,
  Funnel as PFunnel,
  Gavel as PGavel,
  Gear as PGear,
  Globe as PGlobe,
  GraduationCap as PGraduationCap,
  Handshake as PHandshake,
  Hash as PHash,
  Headset as PHeadset,
  HourglassMedium as PHourglassMedium,
  House as PHouse,
  IdentificationCard as PIdentificationCard,
  Info as PInfo,
  Lightbulb as PLightbulb,
  Lightning as PLightning,
  Link as PLink,
  List as PList,
  ListChecks as PListChecks,
  MagnifyingGlass as PMagnifyingGlass,
  MagnifyingGlassMinus as PMagnifyingGlassMinus,
  Moon as PMoon,
  PaperPlaneRight as PPaperPlaneRight,
  Pause as PPause,
  PencilSimple as PPencilSimple,
  Phone as PPhone,
  Play as PPlay,
  Plus as PPlus,
  Printer as PPrinter,
  Prohibit as PProhibit,
  Question as PQuestion,
  Queue as PQueue,
  Rows as PRows,
  Scales as PScales,
  SealCheck as PSealCheck,
  ShareNetwork as PShareNetwork,
  ShieldCheck as PShieldCheck,
  ShoppingBag as PShoppingBag,
  SignIn as PSignIn,
  SignOut as PSignOut,
  Sparkle as PSparkle,
  SquaresFour as PSquaresFour,
  Storefront as PStorefront,
  Student as PStudent,
  Target as PTarget,
  TrademarkRegistered as PTrademarkRegistered,
  Translate as PTranslate,
  Trash as PTrash,
  Tray as PTray,
  UploadSimple as PUploadSimple,
  User as PUser,
  Users as PUsers,
  Warning as PWarning,
  Wheelchair as PWheelchair,
  X as PX,
  XCircle as PXCircle,
  type IconProps as PIconProps,
  type IconWeight,
} from '@phosphor-icons/react'
import { createElement, type ComponentType, type SVGProps } from 'react'

/*
 * Icons: Phosphor (AEGOV standard), inline SVG with currentColor, regular weight by default.
 * Decorative by default (aria-hidden); sized with size-* utilities. Directional icons mirror in RTL.
 */

export type IconProps = Omit<SVGProps<SVGSVGElement>, 'ref'> & { weight?: IconWeight }
type PhosphorIcon = ComponentType<PIconProps>

function make(Icon: PhosphorIcon, mirror = false) {
  const Wrapped = ({ className, ...props }: IconProps) =>
    createElement(Icon, { 'aria-hidden': true, focusable: false, ...props, className: [className ?? 'size-5', mirror ? 'rtl:-scale-x-100' : ''].filter(Boolean).join(' ') } as PIconProps)
  return Wrapped
}

// Navigation / direction (mirrored in RTL)
export const ChevronEndIcon = /* @__PURE__ */ make(PCaretRight, true)
export const ChevronStartIcon = /* @__PURE__ */ make(PCaretLeft, true)
export const ArrowEndIcon = /* @__PURE__ */ make(PArrowRight, true)
export const ReturnIcon = /* @__PURE__ */ make(PArrowUUpLeft, true)
export const ExternalIcon = /* @__PURE__ */ make(PArrowSquareOut, true)
export const ArrowStartIcon = /* @__PURE__ */ make(PArrowLeft, true)
export const ArrowUpEndIcon = /* @__PURE__ */ make(PArrowUpRight, true)
export const SignInIcon = /* @__PURE__ */ make(PSignIn, true)
export const SignOutIcon = /* @__PURE__ */ make(PSignOut, true)
// Not mirrored
export const ChevronDownIcon = /* @__PURE__ */ make(PCaretDown)
export const ArrowUpIcon = /* @__PURE__ */ make(PArrowUp)
export const ArrowDownIcon = /* @__PURE__ */ make(PArrowDown)
export const CheckIcon = /* @__PURE__ */ make(PCheck)
export const CloseIcon = /* @__PURE__ */ make(PX)
export const MenuIcon = /* @__PURE__ */ make(PList)
export const CalendarIcon = /* @__PURE__ */ make(PCalendarBlank)
export const UploadIcon = /* @__PURE__ */ make(PUploadSimple)
export const DownloadIcon = /* @__PURE__ */ make(PDownloadSimple)
export const FileIcon = /* @__PURE__ */ make(PFile)
export const FileTextIcon = /* @__PURE__ */ make(PFileText)
export const FilePdfIcon = /* @__PURE__ */ make(PFilePdf)
export const FileImageIcon = /* @__PURE__ */ make(PFileImage)
export const SearchIcon = /* @__PURE__ */ make(PMagnifyingGlass)
export const InfoIcon = /* @__PURE__ */ make(PInfo)
export const SuccessIcon = /* @__PURE__ */ make(PCheckCircle)
export const WarningIcon = /* @__PURE__ */ make(PWarning)
export const ErrorIcon = /* @__PURE__ */ make(PXCircle)
export const PlusIcon = /* @__PURE__ */ make(PPlus)
export const TrashIcon = /* @__PURE__ */ make(PTrash)
export const GlobeIcon = /* @__PURE__ */ make(PGlobe)
export const UserIcon = /* @__PURE__ */ make(PUser)
/** Universal access symbol (human figure), not the wheelchair: accessibility covers more than mobility. */
/** Accessibility: the wheelchair symbol, as on the UAE Design System site's top bar. */
export const AccessibilityIcon = /* @__PURE__ */ make(PWheelchair)
export const BellIcon = /* @__PURE__ */ make(PBell)
export const ClockIcon = /* @__PURE__ */ make(PClock)
export const HourglassIcon = /* @__PURE__ */ make(PHourglassMedium)
export const CoinsIcon = /* @__PURE__ */ make(PCoins)
export const DevicesIcon = /* @__PURE__ */ make(PDevices)
export const UsersIcon = /* @__PURE__ */ make(PUsers)
export const TransferIcon = /* @__PURE__ */ make(PArrowsLeftRight)
export const ListChecksIcon = /* @__PURE__ */ make(PListChecks)
export const CertificateIcon = /* @__PURE__ */ make(PCertificate)
export const BuildingsIcon = /* @__PURE__ */ make(PBuildings)
export const CopyIcon = /* @__PURE__ */ make(PCopy)
export const HomeIcon = /* @__PURE__ */ make(PHouse)
export const TrayIcon = /* @__PURE__ */ make(PTray)
export const ChartIcon = /* @__PURE__ */ make(PChartBar)
export const FilterIcon = /* @__PURE__ */ make(PFunnel)
export const TranslateIcon = /* @__PURE__ */ make(PTranslate)
export const ShieldIcon = /* @__PURE__ */ make(PShieldCheck)
export const LockIcon = /* @__PURE__ */ make(PLockSimple)
export const QueueIcon = /* @__PURE__ */ make(PQueue)
export const SealCheckIcon = /* @__PURE__ */ make(PSealCheck)
export const SparkleIcon = /* @__PURE__ */ make(PSparkle)
export const PhoneIcon = /* @__PURE__ */ make(PPhone)
export const EmailIcon = /* @__PURE__ */ make(PEnvelope)
export const PrintIcon = /* @__PURE__ */ make(PPrinter)
export const ShareIcon = /* @__PURE__ */ make(PShareNetwork)
export const SettingsIcon = /* @__PURE__ */ make(PGear)
export const RowsIcon = /* @__PURE__ */ make(PRows)
export const GridIcon = /* @__PURE__ */ make(PSquaresFour)
export const FingerprintIcon = /* @__PURE__ */ make(PFingerprint)
export const ScalesIcon = /* @__PURE__ */ make(PScales)
export const SendIcon = /* @__PURE__ */ make(PPaperPlaneRight, true)
export const ProhibitIcon = /* @__PURE__ */ make(PProhibit)
export const EditIcon = /* @__PURE__ */ make(PPencilSimple)
export const LightningIcon = /* @__PURE__ */ make(PLightning)
export const MoonIcon = /* @__PURE__ */ make(PMoon)
export const RefreshIcon = /* @__PURE__ */ make(PArrowClockwise)
export const CompassIcon = /* @__PURE__ */ make(PCompass)
export const CloudWarningIcon = /* @__PURE__ */ make(PCloudWarning)
export const QuestionIcon = /* @__PURE__ */ make(PQuestion)
export const IdCardIcon = /* @__PURE__ */ make(PIdentificationCard)
export const CreditCardIcon = /* @__PURE__ */ make(PCreditCard)
export const ThumbsUpIcon = /* @__PURE__ */ make(PThumbsUp)
export const ThumbsDownIcon = /* @__PURE__ */ make(PThumbsDown)
export const ChatDotsIcon = /* @__PURE__ */ make(PChatCircleDots)
export const PaperPlaneIcon = /* @__PURE__ */ make(PPaperPlaneTilt)
export const PencilLineIcon = /* @__PURE__ */ make(PPencilSimpleLine)
export const ReviewIcon = /* @__PURE__ */ make(PMagnifyingGlass)
export const ConfettiIcon = /* @__PURE__ */ make(PConfetti)
export const FlagIcon = /* @__PURE__ */ make(PFlagBanner)
export const SquaresIcon = /* @__PURE__ */ make(PSquaresFour)
export const MagnifyingGlassMinusIcon = /* @__PURE__ */ make(PMagnifyingGlassMinus)
export const TargetIcon = /* @__PURE__ */ make(PTarget)
export const NumberCircleIcon = /* @__PURE__ */ make(PHash)
export const CircleIcon = /* @__PURE__ */ make(PCircle)
export const FileArrowUpIcon = /* @__PURE__ */ make(PFileArrowUp)
export const LinkIcon = /* @__PURE__ */ make(PLink)
export const PauseIcon = /* @__PURE__ */ make(PPause)
export const PlayIcon = /* @__PURE__ */ make(PPlay)
export const CaretEndIcon = /* @__PURE__ */ make(PCaretRight, true)
export const CaretStartIcon = /* @__PURE__ */ make(PCaretLeft, true)

/** Closed vocabulary for topic/service `icon` keys in service documents (unknown keys get the fallback). */
const topicIcons: Record<string, PhosphorIcon> = {
  certificate: PCertificate,
  license: PIdentificationCard,
  trademark: PTrademarkRegistered,
  business: PBriefcase,
  consumer: PShoppingBag,
  tourism: PAirplaneTilt,
  inspection: PClipboardText,
  document: PFileText,
  support: PHeadset,
  transfer: PArrowsLeftRight,
  student: PStudent,
  school: PGraduationCap,
  education: PGraduationCap,
  patent: PLightbulb,
  agency: PStorefront,
  investment: PChartLineUp,
  legislation: PGavel,
  data: PDatabase,
  partnership: PHandshake,
  payment: PCreditCard,
  quality: PSealCheck,
  industry: PFactory,
  legal: PScales,
  company: PBuildings,
  // Ministry of Economy and Tourism areas without a closer match above
  audit: PCalculator,
  global: PGlobe,
  sme: PRocket,
  copyright: PCopyright,
  compliance: PShieldCheck,
  people: PUsers,
}

/** Phosphor icon for a topic/service `icon` key; a missing or unknown key falls back to the business briefcase
    (Ministry of Economy and Tourism), never a generic grid. */
export function iconFor(key: string | undefined | null): PhosphorIcon {
  return (key && topicIcons[key.toLowerCase()]) || PBriefcase
}

/** Render the icon for a key (decorative). */
export function TopicGlyph({ icon, className = 'size-6', weight = 'regular' }: { icon?: string | null; className?: string; weight?: IconWeight }) {
  return createElement(iconFor(icon), { 'aria-hidden': true, focusable: false, className, weight } as PIconProps)
}

/** Notification type icon keys (closed vocabulary shared with the back office; managed per type in the DB). */
const notificationIcons: Record<string, PhosphorIcon> = {
  bell: PBell,
  'paper-plane': PPaperPlaneTilt,
  'credit-card': PCreditCard,
  hourglass: PHourglass,
  'magnifying-glass': PMagnifyingGlass,
  pencil: PPencilSimpleLine,
  'check-circle': PCheckCircle,
  'x-circle': PXCircle,
  prohibit: PProhibit,
  info: PInfo,
  warning: PWarning,
  calendar: PCalendarBlank,
  clock: PClock,
  'file-text': PFileText,
  chat: PChatCircleDots,
  megaphone: PMegaphone,
  'shield-check': PShieldCheck,
  user: PUser,
  star: PStar,
  gift: PGift,
}

/** Phosphor icon for a notification type's `icon` key; Bell for unknown keys. */
export function notificationIcon(key: string | undefined | null): PhosphorIcon {
  return (key && notificationIcons[key]) || PBell
}

/** The notification icon vocabulary (for pickers in the back office). */
export const NOTIFICATION_ICON_KEYS = Object.keys(notificationIcons)
