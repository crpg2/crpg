<script setup lang="ts">
import type { NavigationMenuItem } from '@nuxt/ui'

import type { PatchNote } from '~/models/patch-note'

import { useUser } from '~/composables/user/use-user'

defineProps<{ latestPatch?: PatchNote }>()

const { settings } = useAppConfig()

const { user, clan } = useUser()
const { t } = useI18n()

const items = computed(() => {
  const common: NavigationMenuItem[] = [
    {
      label: t('nav.main.Leaderboard'),
      to: { name: 'leaderboard' },
      slot: 'leaderboard' as const,
    },
    {
      label: t('nav.main.Credits'),
      to: { name: 'credits' },
    },
  ]

  if (!user.value) {
    return common
  }

  const authed: NavigationMenuItem[] = [
    { label: t('nav.main.Characters'), to: { name: 'characters' } },
    { label: t('nav.main.Captain'), to: { name: 'captain' } },
    { label: t('nav.main.Quests'), to: { name: 'quests' } },
    { label: t('nav.main.Shop'), to: { name: 'shop' } },
    { label: t('nav.main.Marketplace'), to: { name: 'marketplace' } },
    { label: t('nav.main.Clans'), to: { name: 'clans' }, slot: 'clans' },
  ]

  return [...authed, ...common]
})
</script>

<template>
  <UNavigationMenu color="neutral" variant="link" :items>
    <template #list-leading>
      <UFieldGroup>
        <UTooltip
          v-if="latestPatch"
          :text="$t('patchNotes.latestPatch')"
        >
          <UButton
            variant="outline"
            icon="crpg:trumpet"
            :to="latestPatch.url"
            target="_blank"
          >
            <UBadge
              :label="latestPatch.tagName"
              size="sm"
              variant="soft"
            />
          </UButton>
        </UTooltip>

        <UColorModeButton variant="outline" color="primary" />

        <AppInstallationGuide>
          <UTooltip :text="$t('nav.main.Installation')">
            <UButton
              variant="outline"
              icon="crpg:download"
            />
          </UTooltip>
        </AppInstallationGuide>

        <UTooltip :text="$t('nav.main.Community')">
          <UButton
            variant="outline"
            icon="crpg:discord"
            :to="settings.discord"
            target="_blank"
          />
        </UTooltip>

        <UTooltip :text="$t('help.title')">
          <NuxtLink
            v-slot="{ isExactActive, isActive }"
            :to="{ name: 'help' }"
            custom
          >
            <UButton
              icon="crpg:help-circle"
              variant="outline"
              active-variant="subtle"
              :active="isExactActive || isActive"
              :to="{ name: 'help' }"
            />
          </NuxtLink>
        </UTooltip>

        <UTooltip :text="$t('nav.main.Builder')">
          <NuxtLink
            v-slot="{ isExactActive }"
            :to="{ name: 'builder' }"
            custom
          >
            <UButton
              icon="crpg:calculator"
              variant="outline"
              active-variant="subtle"
              :active="isExactActive "
              :to="{ name: 'builder' }"
            />
          </NuxtLink>
        </UTooltip>
      </UFieldGroup>
    </template>

    <template #leaderboard-leading>
      <UIcon name="crpg:trophy-cup" class="size-6 text-gold" />
    </template>

    <template v-if="!clan" #clans-leading>
      <UTooltip data-aq-main-nav-link-tooltip="Explanation">
        <UBadge
          icon="crpg:tag"
          variant="soft"
          size="sm"
        />
        <template #content>
          <div
            class="prose"
            v-html="$t('clanBalancingExplanation')"
          />
        </template>
      </UTooltip>
    </template>
  </UNavigationMenu>
</template>
