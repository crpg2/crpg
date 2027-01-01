<script setup lang="ts">
defineProps<{
  isSaving: boolean
}>()
</script>

<template>
  <span class="flex items-center gap-2 text-sm text-muted" data-aq-captain-auto-save>
    <UIcon :name="isSaving ? 'i-lucide-loader-circle' : 'i-lucide-check'" :class="{ 'animate-spin': isSaving }" />
    {{ isSaving ? $t('captain.autoSave.saving') : $t('captain.autoSave.saved') }}
  </span>
</template>
