<script setup lang="ts">
const { totalShare } = defineProps<{
  multiplier: number | null
  totalShare: number
}>()

const isWrong = computed(() => totalShare !== 0 && totalShare !== 100)
</script>

<template>
  <UiCard :label="$t('captain.army.title')">
    <template v-if="multiplier !== null">
      <div class="text-4xl font-bold text-primary" data-aq-captain-army-size>
        {{ $t('captain.size', { multiplier: $n(multiplier, 'decimal') }) }}
      </div>
      <p class="mt-2 text-sm text-muted">
        {{ $t('captain.army.desc') }}
      </p>
    </template>

    <div class="mt-4 grid grid-cols-2 gap-2">
      <UiSimpleTableRow :label="$t('captain.army.assigned')">
        <span :class="{ 'text-error': isWrong }" data-aq-captain-total-share>{{ totalShare }}%</span>
      </UiSimpleTableRow>
      <UiSimpleTableRow :label="$t('captain.army.left')" :value="`${100 - totalShare}%`" />
    </div>
  </UiCard>
</template>
