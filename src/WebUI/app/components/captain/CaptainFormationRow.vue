<script setup lang="ts">
import type { CaptainFormationSlot } from '~/models/captain'

const { slotValue, dragging } = defineProps<{
  slotValue: CaptainFormationSlot
  /** Share of the army, once the shares are scaled to add up to 100. */
  percentage: number
  presetName?: string
  dragging: boolean
}>()

const emit = defineEmits<{
  'dragPreset': [event: DragEvent]
  'dragEnd': []
  'dropPreset': []
  'remove': []
  'update:share': [share: number]
}>()

const shareModel = computed({
  get: () => slotValue.share,
  set: value => emit('update:share', value ?? 0),
})

const [isOver, toggleOver] = useToggle()
watch(() => dragging, () => toggleOver(false))

const onDragOver = (e: DragEvent) => {
  if (dragging) {
    e.preventDefault() // Accepts the drop.
    toggleOver(true)
  }
}

const onDragLeave = (e: DragEvent) => {
  // Also fired when moving over a child.
  if (!(e.currentTarget as HTMLElement).contains(e.relatedTarget as Node | null)) {
    toggleOver(false)
  }
}
</script>

<template>
  <div
    class="
      grid min-h-14 grid-cols-[auto_1fr_1.5fr_auto] items-center gap-4 rounded-md bg-elevated/50
      px-4 py-2 ring-2
    "
    :class="isOver ? 'ring-success' : dragging ? 'ring-default' : 'ring-transparent'"
    :data-aq-captain-formation="slotValue.number"
    @dragenter="onDragOver"
    @dragover="onDragOver"
    @dragleave="onDragLeave"
    @drop.prevent="$emit('dropPreset')"
  >
    <UKbd size="lg" :value="String(slotValue.number)" />

    <template v-if="slotValue.captainPresetId !== null">
      <div
        class="flex cursor-grab items-center gap-2 truncate font-semibold"
        draggable="true"
        data-aq-captain-formation-preset
        @dragstart="$emit('dragPreset', $event)"
        @dragend="$emit('dragEnd')"
      >
        <UIcon name="i-lucide-grip-vertical" class="shrink-0 text-dimmed" />
        <span class="truncate">{{ presetName }}</span>
      </div>

      <div class="flex items-center gap-3">
        <USlider
          class="flex-1"
          :model-value="shareModel"
          :min="0"
          :max="100"
          @update:model-value="(value) => {
            if (typeof value === 'number') {
              shareModel = value
            }
          }"
        />
        <UInputNumber
          v-model="shareModel"
          class="w-28"
          color="neutral"
          :min="0"
          :max="100"
        />
        <span class="w-12 text-right font-semibold tabular-nums" data-aq-captain-formation-percentage>{{ percentage }}%</span>
      </div>

      <UTooltip :text="$t('captain.formation.remove')">
        <UButton
          variant="ghost"
          color="neutral"
          size="sm"
          icon="crpg:close"
          data-aq-captain-formation-remove
          @click="$emit('remove')"
        />
      </UTooltip>
    </template>

    <span v-else class="col-span-3 text-sm text-dimmed">
      {{ $t('captain.formation.empty') }}
    </span>
  </div>
</template>
