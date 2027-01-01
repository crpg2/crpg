<script setup lang="ts">
import type { AutoSaveStatus } from '~/composables/utils/use-auto-save'

const { status, hasUnsavedCharacteristics = false } = defineProps<{
  status: AutoSaveStatus
  hasUnsavedCharacteristics?: boolean
}>()

const display = computed(() => {
  if (status === 'saving') {
    return { icon: 'i-lucide-loader-circle', class: 'text-muted', text: 'captain.autoSave.saving' }
  }
  if (status === 'failed') {
    return { icon: 'crpg:alert', class: 'text-error', text: 'captain.autoSave.failed' }
  }
  return hasUnsavedCharacteristics
    ? { icon: 'crpg:alert', class: 'text-warning', text: 'captain.autoSave.unsavedCharacteristics' }
    : { icon: 'i-lucide-check', class: 'text-muted', text: 'captain.autoSave.saved' }
})
</script>

<template>
  <span class="flex items-center gap-2 text-sm" :class="display.class" :data-aq-captain-auto-save="status">
    <UIcon :name="display.icon" :class="{ 'animate-spin': status === 'saving' }" />
    {{ $t(display.text) }}
  </span>
</template>
