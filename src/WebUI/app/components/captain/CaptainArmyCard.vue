<script setup lang="ts">
defineProps<{
  multiplier: number | null
}>()
</script>

<template>
  <UiCard v-if="multiplier !== null" :label="$t('captain.army.title')">
    <div class="text-4xl font-bold text-primary" data-aq-captain-army-size>
      {{ $t('captain.size', { multiplier: $n(multiplier, 'decimal') }) }}
    </div>
    <p class="mt-2 text-sm text-muted">
      {{ $t('captain.army.desc') }}
    </p>
  </UiCard>
</template>
