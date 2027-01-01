<script setup lang="ts">
defineEmits<{
  close: [boolean]
}>()
</script>

<template>
  <UModal
    :title="$t('captain.unsaved.title')"
    :description="$t('captain.unsaved.desc')"
    :ui="{ footer: 'flex items-center justify-center gap-4' }"
  >
    <template #footer>
      <UButton
        variant="outline"
        size="xl"
        block
        :label="$t('captain.unsaved.stay')"
        data-aq-captain-unsaved="stay"
        @click="$emit('close', false)"
      />
      <UButton
        color="error"
        size="xl"
        block
        :label="$t('captain.unsaved.leave')"
        data-aq-captain-unsaved="leave"
        @click="$emit('close', true)"
      />
    </template>
  </UModal>
</template>
