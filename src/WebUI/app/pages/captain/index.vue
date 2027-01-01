<script setup lang="ts">
import { captainMaxFormations, captainMaxPresets, captainPresetLevel } from '~root/data/constants.json'

import type { CaptainFormationSlot } from '~/models/captain'

import { useMainHeader } from '~/composables/app/use-main-header'
import { useCaptain } from '~/composables/captain/use-captain'
import { useConfirmUnsaved } from '~/composables/captain/use-confirm-unsaved'
import { useUser } from '~/composables/user/use-user'
import { useUserItemsProvider } from '~/composables/user/use-user-items'
import { useAsyncCallback } from '~/composables/utils/use-async-callback'
import { useAutoSave } from '~/composables/utils/use-auto-save'
import {
  computeCaptainArmyMultiplier,
  computeCaptainBotCost,
  createCaptainFormationSlots,
  createCaptainPreset,
  getUsedCaptainFormations,
  isUserItemUsable,
  scaleShares,
  setFormationPreset,
  splitSharesEvenly,
  swapFormations,
  updateCaptainFormations,
} from '~/services/captain-service'
import { createDefaultCharacteristic } from '~/services/character-service'

const { t } = useI18n()
const { user } = useUser()
const { data: userItems } = useUserItemsProvider()
const { mainHeaderHeight } = useMainHeader()
const { presets, refreshPresets, formations } = useCaptain()

const presetViews = computed(() => presets.value.map((preset) => {
  const items = preset.items.map((equippedItem) => {
    // The items of the user also tell if they are in the clan armory.
    const userItem = userItems.value.find(({ id }) => id === equippedItem.userItem.id) ?? equippedItem.userItem
    return { ...equippedItem, usable: isUserItemUsable(userItem, user.value!.id) }
  })
  return { preset, items, cost: computeCaptainBotCost(items.filter(({ usable }) => usable), preset.characteristics) }
}))

const slots = ref<CaptainFormationSlot[]>(createCaptainFormationSlots(formations.value))
const scaledSlots = computed(() => scaleShares(slots.value))
const { status } = useAutoSave(computed(() => getUsedCaptainFormations(scaledSlots.value)), {
  saved: formations,
  save: async (newFormations) => {
    formations.value = await updateCaptainFormations(newFormations)
  },
  onRefused: () => {
    slots.value = createCaptainFormationSlots(formations.value)
  },
})
useConfirmUnsaved(() => status.value === 'failed')

const armyMultiplier = computed(() => computeCaptainArmyMultiplier(
  getUsedCaptainFormations(scaledSlots.value).map(({ captainPresetId, share }) => ({
    cost: presetViews.value.find(({ preset }) => preset.id === captainPresetId)?.cost ?? 0,
    share,
  })),
))

const hasFormations = computed(() => getUsedCaptainFormations(slots.value).length > 0)

const setShare = (number: number, share: number) => {
  slots.value = slots.value.map(slot => slot.number === number ? { ...slot, share } : slot)
}

/** Preset being dragged, from the list or from a formation. */
const dragged = ref<{ captainPresetId: number, formationNumber: number | null } | null>(null)

const onDragStart = (e: DragEvent, captainPresetId: number, formationNumber: number | null = null) => {
  dragged.value = { captainPresetId, formationNumber }
  const element = e.currentTarget as HTMLElement
  const { left, top } = element.getBoundingClientRect()
  // By default, it would be the link of the preset and the image of the item under the cursor.
  e.dataTransfer!.clearData()
  e.dataTransfer!.setData('text/plain', '')
  e.dataTransfer!.setDragImage(element, e.clientX - left, e.clientY - top)
}

const onDragEnd = () => {
  dragged.value = null
}

const onDrop = (number: number) => {
  if (!dragged.value) {
    return
  }
  const { captainPresetId, formationNumber } = dragged.value
  slots.value = formationNumber === null
    ? setFormationPreset(slots.value, number, captainPresetId)
    : swapFormations(slots.value, formationNumber, number)
  onDragEnd()
}

const [onCreatePreset] = useAsyncCallback(async () => {
  const { id } = await createCaptainPreset({
    name: t('captain.preset.defaultName', { number: presets.value.length + 1 }),
    characteristics: createDefaultCharacteristic(captainPresetLevel),
    items: [],
  })
  await refreshPresets()
  await navigateTo({ name: 'captain-presets-id', params: { id } })
})
</script>

<template>
  <div class="space-y-8">
    <div class="space-y-3 text-center">
      <UiHeading :title="$t('captain.title')" />
      <p class="text-muted">
        {{ $t('captain.intro', { count: captainMaxFormations }) }}
      </p>
    </div>

    <div class="grid grid-cols-12 items-start gap-6">
      <div class="col-span-7 space-y-6">
        <CaptainArmyCard :multiplier="armyMultiplier" />

        <UiCard :label="$t('captain.formation.title')" :ui="{ body: 'space-y-3' }">
          <p v-if="hasFormations" class="text-sm text-muted">
            {{ $t('captain.formation.hint') }}
          </p>

          <UAlert
            v-else
            color="neutral"
            variant="soft"
            icon="crpg:help-circle"
            :title="presets.length ? undefined : $t('captain.formation.noPreset')"
            :description="$t('captain.formation.default')"
          />

          <CaptainFormationRow
            v-for="(slot, i) in slots"
            :key="slot.number"
            :slot-value="slot"
            :percentage="scaledSlots[i]!.share"
            :preset-name="presets.find(({ id }) => id === slot.captainPresetId)?.name"
            :dragging="dragged !== null"
            @drag-preset="(e) => onDragStart(e, slot.captainPresetId!, slot.number)"
            @drag-end="onDragEnd"
            @drop-preset="onDrop(slot.number)"
            @remove="slots = setFormationPreset(slots, slot.number, null)"
            @update:share="(share) => setShare(slot.number, share)"
          />

          <template #footer>
            <div class="flex items-center justify-between gap-3">
              <CaptainAutoSaveStatus :status />
              <UButton
                variant="outline"
                color="neutral"
                :disabled="!hasFormations"
                :label="$t('captain.formation.splitEvenly')"
                @click="slots = splitSharesEvenly(slots)"
              />
            </div>
          </template>
        </UiCard>
      </div>

      <!-- With its own scroll, so that the formations stay in view while dragging any preset. -->
      <div
        class="sticky col-span-5 flex flex-col gap-4"
        :style="{ top: `calc(${mainHeaderHeight}px + 1rem)`, maxHeight: `calc(100vh - ${mainHeaderHeight}px - 2rem)` }"
      >
        <div class="flex items-center justify-between gap-4">
          <UiTextView variant="h3">
            {{ $t('captain.preset.title') }} ({{ presets.length }}/{{ captainMaxPresets }})
          </UiTextView>
          <UTooltip
            :disabled="presets.length < captainMaxPresets"
            :text="$t('captain.preset.limit', { limit: captainMaxPresets })"
          >
            <UButton
              icon="crpg:add"
              :disabled="presets.length >= captainMaxPresets"
              :label="$t('captain.preset.create')"
              data-aq-captain-create-preset
              @click="onCreatePreset"
            />
          </UTooltip>
        </div>

        <UCard v-if="!presets.length">
          <UiResultNotFound :message="$t('captain.preset.empty')" />
        </UCard>

        <template v-else>
          <p class="text-sm text-muted">
            {{ $t('captain.preset.hint') }}
          </p>
          <div class="space-y-4 overflow-y-auto p-1">
            <CaptainPresetCard
              v-for="{ preset, items, cost } in presetViews"
              :key="preset.id"
              :preset
              :items
              :multiplier="computeCaptainArmyMultiplier([{ cost, share: 100 }])!"
              class="cursor-grab"
              draggable="true"
              @dragstart="(e: DragEvent) => onDragStart(e, preset.id)"
              @dragend="onDragEnd"
            />
          </div>
        </template>
      </div>
    </div>
  </div>
</template>
