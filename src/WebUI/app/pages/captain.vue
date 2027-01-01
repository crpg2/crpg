<script setup lang="ts">
import { useCaptainFormationsProvider, useCaptainPresetsProvider } from '~/composables/captain/use-captain'
import { SomeRole } from '~/models/role'

definePageMeta({
  roles: SomeRole,
  middleware: [
    async () => {
      await Promise.all([
        useCaptainPresetsProvider().execute(),
        useCaptainFormationsProvider().execute(),
      ])
    },
  ],
})
</script>

<template>
  <UContainer class="py-6">
    <NuxtPage />
  </UContainer>
</template>
