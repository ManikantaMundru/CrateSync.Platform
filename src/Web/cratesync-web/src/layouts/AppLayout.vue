<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useTenantSettingsStore } from '@/stores/tenantSettings'
import {
  CBadge,
  CButton,
} from '@coreui/vue'
import {
  RouterLink,
  RouterView,
  useRoute,
} from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import {
  themeService,
  type ThemePreference,
} from '@/services/theme'

const auth = useAuthStore()
const route = useRoute()
const sidebarOpen = ref(false)
const themePreference = ref<ThemePreference>(
  themeService.getPreference(),
)

const initials = computed(() => {
  const name =
    auth.me?.displayName?.trim() ?? ''

  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('') || 'CS'
})

const currentTenant = computed(
  () => auth.me?.currentTenant ?? null,
)

const tenantId = computed(
  () => currentTenant.value?.tenantId ?? null,
)

const settingsStore = useTenantSettingsStore()
watch(
  () => auth.isAuthenticated ? tenantId.value : null,
  (id) => {
    settingsStore.clear()
    if (id)
      void settingsStore.load(id).catch(() => { /* settings remain unset */ })
  },
  { immediate: true },
)

const organisationCount = computed(
  () => auth.me?.tenants.length ?? 0,
)

const isSuperAdminSession = computed(
  () =>
    currentTenant.value?.accessMode ===
    'SuperAdmin',
)

const canSwitchOrganisation = computed(
  () =>
    !isSuperAdminSession.value &&
    organisationCount.value > 1 &&
    route.path !== '/',
)

const canManageTenant = computed(
  () =>
    isSuperAdminSession.value ||
    currentTenant.value?.roles.includes('TenantOwner') === true ||
    currentTenant.value?.roles.includes(
      'TenantAdmin',
    ) === true,
)

const showHome = computed(
  () =>
    !currentTenant.value ||
    auth.isSuperAdmin ||
    organisationCount.value > 1,
)

const tenantLinks = computed(() => {
  if (!tenantId.value)
    return []

  const links = [
    {
      label: settingsStore.terminology('dashboard'),
      suffix: '',
      icon: 'cil-speedometer',
    },
    {
      label: settingsStore.terminology('products'),
      suffix: '/products',
      icon: 'cil-list',
    },
    {
      label: settingsStore.terminology('sales'),
      suffix: '/sales',
      icon: 'cil-cart',
    },
    {
      label: settingsStore.terminology('inboundShipments'),
      suffix: '/shipments',
      icon: 'cil-truck',
    },
    {
      label: settingsStore.terminology('inventory'),
      suffix: '/inventory',
      icon: 'cil-storage',
    },
    {
      label: settingsStore.terminology('customers'),
      suffix: '/customers',
      icon: 'cil-people',
    },
    {
      label: settingsStore.terminology('suppliers'),
      suffix: '/suppliers',
      icon: 'cil-user',
    },
    {
      label: settingsStore.terminology('finance'),
      suffix: '/finance',
      icon: 'cil-money',
    },
    {
      label: settingsStore.terminology('warehouses'),
      suffix: '/warehouses',
      icon: 'cil-industry',
    },
  ]

  if (canManageTenant.value || currentTenant.value?.roles.includes('Finance')) {
    links.push({ label: 'Reports', suffix: '/reports', icon: 'cil-chart' })
  }

  if (canManageTenant.value) {
    links.push({
      label: 'Settings',
      suffix: '/settings',
      icon: 'cil-settings',
    })
    links.push({
      label: settingsStore.terminology('users'),
      suffix: '/users',
      icon: 'cil-people',
    })
  }

  const roles = currentTenant.value?.roles ?? []
  const financial = isSuperAdminSession.value || roles.includes('TenantOwner') || roles.includes('Finance')
  const tenantWide = financial || roles.includes('TenantAdmin') || roles.includes('Viewer')
  return links.filter(link => (link.suffix !== '/finance' || financial) &&
    (tenantWide || ['', '/shipments', '/inventory'].includes(link.suffix) ||
      (currentTenant.value?.warehouses.some(w => w.role === 'WarehouseAdmin') === true && ['/customers', '/sales'].includes(link.suffix)))).map((link) => ({
    ...link,
    to:
      `/tenant/${tenantId.value}${link.suffix}`,
  }))
})

function closeSidebar() {
  sidebarOpen.value = false
}

function isActive(path: string) {
  return route.path === path
}

function leaveOrganisation() {
  settingsStore.clear()
  auth.exitTenant('/')
}

function changeTheme(
  event: Event,
) {
  const value =
    (event.target as HTMLSelectElement)
      .value as ThemePreference

  themePreference.value = value
  themeService.setPreference(value)
}
</script>

<template>
  <div class="app-shell">
    <div
      v-if="sidebarOpen"
      class="sidebar-backdrop"
      @click="closeSidebar"
    />

    <aside
      class="app-sidebar"
      :class="{ 'is-open': sidebarOpen }"
    >
      <div class="brand-block">
        <div class="brand-mark">C</div>
        <div>
          <div class="brand-name">CrateSync</div>
          <div class="brand-subtitle">
            Operations Platform
          </div>
        </div>
      </div>

      <nav class="sidebar-nav">
        <RouterLink
          v-if="showHome"
          class="nav-entry"
          :class="{ active: isActive('/') }"
          to="/"
          @click="closeSidebar"
        >
          <i
            class="nav-icon cil-home"
            aria-hidden="true"
          />
          <span>Home</span>
        </RouterLink>

        <RouterLink
          v-if="
            auth.me?.platform
              .canAccessAdminPortal
          "
          class="nav-entry"
          :class="{
            active:
              route.path === '/admin',
          }"
          to="/admin"
          @click="closeSidebar"
        >
          <i
            class="nav-icon cil-settings"
            aria-hidden="true"
          />
          <span>Platform Administration</span>
        </RouterLink>

        <RouterLink
          v-if="auth.isSuperAdmin"
          class="nav-entry"
          :class="{ active: isActive('/admin/outbox') }"
          to="/admin/outbox"
          @click="closeSidebar"
        >
          <i class="nav-icon cil-speedometer" aria-hidden="true" />
          <span>Outbox monitoring</span>
        </RouterLink>

        <template v-if="tenantId">
          <div class="nav-section-label">
            {{ currentTenant?.name }}
          </div>

          <RouterLink
            v-for="link in tenantLinks"
            :key="link.to"
            class="nav-entry"
            :class="{
              active:
                route.path === link.to,
            }"
            :to="link.to"
            @click="closeSidebar"
          >
            <i
              class="nav-icon"
              :class="link.icon"
              aria-hidden="true"
            />
            <span>{{ link.label }}</span>
          </RouterLink>
        </template>
        <RouterLink
          class="nav-entry"
          :class="{ active: isActive('/docs') }"
          to="/docs"
          @click="closeSidebar"
        >
          <i class="nav-icon cil-list" aria-hidden="true" />
          <span>Docs</span>
        </RouterLink>
      </nav>

      <div class="sidebar-footer">
        <div class="user-summary">
          <div class="avatar-circle">
            {{ initials }}
          </div>
          <div class="user-copy">
            <strong>
              {{ auth.me?.displayName }}
            </strong>
            <small>
              {{
                auth.me?.email ??
                'Signed in'
              }}
            </small>
          </div>
        </div>
      </div>
    </aside>

    <div class="app-main">
      <header class="app-header">
        <button
          class="mobile-menu-button"
          type="button"
          aria-label="Open navigation"
          @click="sidebarOpen = true"
        >
          ☰
        </button>

        <div class="header-title">
          <strong>CrateSync</strong>
          <span v-if="currentTenant">
            {{ currentTenant.name }}
          </span>
          <span v-else>
            Platform workspace
          </span>
        </div>

        <div class="header-actions">
          <label
            class="theme-control"
            title="Theme"
          >
            <span class="theme-label">
              Theme
            </span>
            <select
              :value="themePreference"
              class="theme-select"
              aria-label="Theme"
              @change="changeTheme"
            >
              <option value="light">
                Light
              </option>
              <option value="dark">
                Dark
              </option>
              <option value="system">
                System
              </option>
            </select>
          </label>

          <CBadge
            v-if="isSuperAdminSession"
            color="warning"
          >
            Platform admin mode
          </CBadge>

          <CButton
            v-if="isSuperAdminSession"
            color="secondary"
            variant="outline"
            size="sm"
            @click="leaveOrganisation"
          >
            <i
              class="button-icon cil-arrow-left"
              aria-hidden="true"
            />
            Return to platform
          </CButton>

          <CButton
            v-else-if="canSwitchOrganisation"
            color="secondary"
            variant="outline"
            size="sm"
            @click="leaveOrganisation"
          >
            <i
              class="button-icon cil-swap-horizontal"
              aria-hidden="true"
            />
            Switch organisation
          </CButton>

          <CButton
            color="secondary"
            variant="outline"
            size="sm"
            @click="settingsStore.clear(); auth.logout()"
          >
            <i
              class="button-icon cil-account-logout"
              aria-hidden="true"
            />
            Sign out
          </CButton>
        </div>
      </header>

      <div
        v-if="isSuperAdminSession"
        class="platform-admin-banner"
      >
        <strong>
          Platform administrator mode
        </strong>
        <span>
          You are operating inside
          <strong>{{ currentTenant?.name }}</strong>
          using SuperAdmin access.
        </span>
      </div>

      <main class="content-area">
        <RouterView />
      </main>
    </div>
  </div>
</template>
