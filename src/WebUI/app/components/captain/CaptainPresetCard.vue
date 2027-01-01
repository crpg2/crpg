<script setup lang="ts">
import type { CaptainPreset } from '~/models/captain'
import type { EquippedItem } from '~/models/character'

defineProps<{
  preset: CaptainPreset
  items: (EquippedItem & { usable: boolean })[]
  multiplier: number
}>()
</script>

<template>
  <NuxtLink :to="{ name: 'captain-presets-id', params: { id: preset.id } }" class="block" data-aq-captain-preset>
    <UCard
      class="hover:ring-accented"
      :ui="{ header: 'flex items-center justify-between gap-4 py-2!', body: 'py-3!' }"
    >
      <template #header>
        <UiTextView variant="h5" class="truncate">
          {{ preset.name }}
        </UiTextView>
        <UBadge variant="soft" color="neutral" class="shrink-0" :label="$t('captain.size', { multiplier: $n(multiplier, 'decimal') })" />
      </template>

      <div v-if="items.length" class="grid grid-cols-6 gap-2">
        <ItemCard
          v-for="{ slot, userItem, usable } in items"
          :key="slot"
          :item="userItem.item"
          class="aspect-4/3 h-auto"
          :class="{ 'opacity-50': !usable }"
        >
          <template v-if="!usable" #badges-top-right>
            <UTooltip :text="$t('captain.preset.unavailableItem')">
              <UBadge color="error" variant="soft" size="sm" icon="crpg:alert" />
            </UTooltip>
          </template>
        </ItemCard>
      </div>
      <p v-else class="text-sm text-muted">
        {{ $t('character.inventory.empty') }}
      </p>
    </UCard>
  </NuxtLink>
</template>
