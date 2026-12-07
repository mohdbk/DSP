import { displayName, getClaimValues, useAuthMode, useDisplaySettings, useLocale } from '@/shared'
import { CaretUpDownIcon, DesktopIcon, MoonIcon, SignOutIcon, SunIcon, TranslateIcon } from '@phosphor-icons/react'
import { useAuth } from 'react-oidc-context'
import { meName, useAccess } from '@/access/useAccess'
import { useSignOut } from '@/access/useSignOut'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Badge } from '@/components/ui/badge'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuGroup,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuSeparator,
  DropdownMenuSub,
  DropdownMenuSubContent,
  DropdownMenuSubTrigger,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { SidebarMenu, SidebarMenuButton, SidebarMenuItem } from '@/components/ui/sidebar'
import { useSidebar } from '@/components/ui/sidebar-context'

const initials = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0])
    .join('')
    .toUpperCase()

/** Signed-in staff member: name, roles, language, theme and sign out. */
export function UserMenu() {
  const { t, l, lang, languages, setLanguage, dir } = useLocale()
  const auth = useAuth()
  const signOut = useSignOut()
  const { me } = useAccess()
  const { isMobile } = useSidebar()
  const [display, setDisplay] = useDisplaySettings()
  const devMode = useAuthMode() === 'dev'
  const name = displayName(auth.user, lang) || meName(me, l)
  const roles = me.roles.length ? me.roles : getClaimValues(auth.user, 'role')

  return (
    <SidebarMenu>
      <SidebarMenuItem>
        <DropdownMenu dir={dir}>
          <DropdownMenuTrigger asChild>
            <SidebarMenuButton size="lg" className="data-[state=open]:bg-sidebar-accent data-[state=open]:text-sidebar-accent-foreground" aria-label={t('shell.account')}>
              <Avatar className="size-8 rounded-lg">
                <AvatarFallback className="rounded-lg bg-sidebar-primary text-xs text-sidebar-primary-foreground">{initials(name)}</AvatarFallback>
              </Avatar>
              <span className="grid flex-1 text-start text-sm leading-tight">
                <span className="truncate font-medium">{name}</span>
                <span className="truncate text-xs text-muted-foreground" dir="ltr">
                  {roles.join(', ')}
                </span>
              </span>
              <CaretUpDownIcon className="ms-auto size-4" aria-hidden="true" />
            </SidebarMenuButton>
          </DropdownMenuTrigger>
          <DropdownMenuContent className="min-w-60 rounded-lg" side={isMobile ? 'bottom' : 'top'} align="end" sideOffset={4}>
            <DropdownMenuLabel className="font-normal">
              <div className="grid gap-1">
                <span className="text-sm font-medium">{name}</span>
                {roles.length > 0 && (
                  <span className="flex flex-wrap gap-1">
                    {roles.map((r) => (
                      <Badge key={r} variant="outline" dir="ltr">
                        {r}
                      </Badge>
                    ))}
                  </span>
                )}
                {devMode && (
                  <Badge variant="red" className="mt-1">
                    {t('devAuth.badge')}
                  </Badge>
                )}
              </div>
            </DropdownMenuLabel>
            <DropdownMenuSeparator />
            <DropdownMenuGroup>
              <DropdownMenuSub>
                <DropdownMenuSubTrigger>
                  <TranslateIcon aria-hidden="true" />
                  {t('shell.language')}
                </DropdownMenuSubTrigger>
                <DropdownMenuSubContent>
                  <DropdownMenuRadioGroup value={lang} onValueChange={setLanguage}>
                    {languages.map((x) => (
                      <DropdownMenuRadioItem key={x.code} value={x.code}>
                        <span lang={x.code} dir={x.dir}>
                          {x.nativeName}
                        </span>
                      </DropdownMenuRadioItem>
                    ))}
                  </DropdownMenuRadioGroup>
                </DropdownMenuSubContent>
              </DropdownMenuSub>
              <DropdownMenuSub>
                <DropdownMenuSubTrigger>
                  {display.theme === 'dark' ? <MoonIcon aria-hidden="true" /> : display.theme === 'light' ? <SunIcon aria-hidden="true" /> : <DesktopIcon aria-hidden="true" />}
                  {t('shell.theme')}
                </DropdownMenuSubTrigger>
                <DropdownMenuSubContent>
                  <DropdownMenuRadioGroup value={display.theme} onValueChange={(v) => setDisplay({ theme: v as 'light' | 'dark' | 'auto' })}>
                    <DropdownMenuRadioItem value="light">{t('a11y.light')}</DropdownMenuRadioItem>
                    <DropdownMenuRadioItem value="dark">{t('a11y.dark')}</DropdownMenuRadioItem>
                    <DropdownMenuRadioItem value="auto">{t('a11y.auto')}</DropdownMenuRadioItem>
                  </DropdownMenuRadioGroup>
                </DropdownMenuSubContent>
              </DropdownMenuSub>
            </DropdownMenuGroup>
            <DropdownMenuSeparator />
            <DropdownMenuItem onSelect={signOut}>
              <SignOutIcon className="rtl:-scale-x-100" aria-hidden="true" />
              {t('auth.logout')}
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </SidebarMenuItem>
    </SidebarMenu>
  )
}
