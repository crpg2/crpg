<script setup lang="ts">
import type { TabsItem } from '@nuxt/ui'

import { vOnLongPress } from '@vueuse/components'
import { useStorage } from '@vueuse/core'
import { captainPresetLevel } from '~root/data/constants.json'

import type { ItemSlot } from '~/models/item'
import type { UserItem } from '~/models/user'
import type { SortingConfig } from '~/services/item-search-service'

import { useMainHeader } from '~/composables/app/use-main-header'
import { useCaptain } from '~/composables/captain/use-captain'
import { useCaptainPresetEditor } from '~/composables/captain/use-captain-preset-editor'
import { useConfirmUnsaved } from '~/composables/captain/use-confirm-unsaved'
import { provideInventoryDnD } from '~/composables/character/inventory/use-inventory-dnd'
import { useInventoryQuickEquip } from '~/composables/character/inventory/use-inventory-quick-equip'
import { useItemDetail } from '~/composables/item/use-item-detail'
import { useUser } from '~/composables/user/use-user'
import { useUserItemsProvider } from '~/composables/user/use-user-items'
import { useAsyncCallback } from '~/composables/utils/use-async-callback'
import { useAutoSave } from '~/composables/utils/use-auto-save'
import { CHARACTERISTIC_CONVERSION } from '~/models/character'
import { computeCaptainArmyMultiplier, computeCaptainBotCost, deleteCaptainPreset, isUserItemUsable, updateCaptainPreset } from '~/services/captain-service'
import { computeOverallItemsStats, validateItemNotMeetRequirement } from '~/services/character-service'

const presetNameMaxLength = 50

const { t } = useI18n()
const route = useRoute('captain-presets-id')
const { user } = useUser()
const { mainHeaderHeight } = useMainHeader()
const { data: userItems, pending: loadingUserItems } = useUserItemsProvider()
const { presets, refreshPresets, refreshFormations } = useCaptain()

const presetId = Number(route.params.id)
const preset = presets.value.find(({ id }) => id === presetId)
if (!preset) {
  throw createError({ statusCode: 404, statusMessage: 'Preset not found' })
}

const {
  name,
  items,
  equippedItemsBySlot,
  onUpdateCharacterItems,
  builder,
  convertCharacteristics,
  resetBuild,
  areCharacteristicsDirty,
  confirmCharacteristics,
  saved,
  update,
  onSaved,
  restoreSaved,
} = useCaptainPresetEditor(preset, userItems)
const {
  characteristics,
  canConvertAttributesToSkills,
  canConvertSkillsToAttributes,
  getCharacteristicState,
  onInputWithAutoClamp,
  onFillField,
  onResetField,
  isChangeValid,
  healthPoints,
} = builder

const inventoryTarget = { equippedItemsBySlot, onUpdateCharacterItems }
const { onDragStart, onDragEnd, dragging } = provideInventoryDnD(inventoryTarget)
const { onQuickEquip, onQuickUnEquip } = useInventoryQuickEquip(inventoryTarget)
const { toggleItemDetail } = useItemDetail()

const onClickItem = (e: PointerEvent, userItem: UserItem, slot?: ItemSlot) => {
  if (e.ctrlKey) {
    slot ? onQuickUnEquip(slot) : onQuickEquip(userItem)
    return
  }
  toggleItemDetail(e.target as HTMLElement, userItem.item.id, userItem.id)
}

const equippedItemIds = computed(() => items.value.map(({ userItem }) => userItem.id))
const itemsOverallStats = computed(() => computeOverallItemsStats(items.value.map(({ userItem }) => userItem.item)))
const multiplier = computed(() => computeCaptainArmyMultiplier([{
  cost: computeCaptainBotCost(
    items.value.filter(({ userItem }) =>
      isUserItemUsable(userItems.value.find(({ id }) => id === userItem.id) ?? userItem, user.value!.id)),
    characteristics.value,
  ),
  share: 100,
}])!)

const { flush, status } = useAutoSave(update, {
  saved,
  save: async (newPreset) => {
    const savedPreset = await updateCaptainPreset(presetId, newPreset)
    onSaved(newPreset, savedPreset)
    presets.value = presets.value.map(p => p.id === presetId ? savedPreset : p)
  },
  onRefused: restoreSaved,
})

const isDeleted = ref(false)
useConfirmUnsaved(() => !isDeleted.value && (areCharacteristicsDirty.value || status.value === 'failed'))

const [onSaveCharacteristics] = useAsyncCallback(async () => {
  confirmCharacteristics()
  await flush()
}, { successMessage: t('captain.preset.notify.characteristicsSaved') })

const [onDelete] = useAsyncCallback(async () => {
  await deleteCaptainPreset(presetId)
  isDeleted.value = true
  restoreSaved()
  await Promise.all([refreshPresets(), refreshFormations()])
  await navigateTo({ name: 'captain' })
}, { successMessage: t('captain.preset.notify.deleted') })

const tab = ref<'items' | 'characteristics'>('items')
const tabs = computed<TabsItem[]>(() => [
  { label: t('captain.preset.items'), value: 'items' },
  {
    label: t('captain.preset.characteristics'),
    value: 'characteristics',
    ...(areCharacteristicsDirty.value && { icon: 'crpg:alert' }),
  },
])

const sortingConfig: SortingConfig = {
  price_asc: { field: 'price', order: 'asc' },
  price_desc: { field: 'price', order: 'desc' },
  rank_desc: { field: 'rank', order: 'desc' },
  type_asc: { field: 'type', order: 'asc' },
}
const sortingModel = useStorage<string>('captain-inventory-sorting', 'rank_desc')
</script>

<template>
  <div class="space-y-6 pb-20">
    <div class="flex items-end gap-4">
      <AppBackButton :to="{ name: 'captain' }" />
      <UFormField :label="$t('captain.preset.name')" class="w-80">
        <UInput
          v-model="name"
          class="w-full"
          size="xl"
          :maxlength="presetNameMaxLength"
          data-aq-captain-preset-name
          @blur="name = update.name"
        />
      </UFormField>
      <UBadge
        variant="soft"
        color="neutral"
        size="xl"
        :label="$t('captain.preset.level', { level: captainPresetLevel })"
      />
      <UTabs
        v-model="tab"
        class="ml-auto"
        :content="false"
        :items="tabs"
        size="xl"
      />
    </div>

    <div v-if="tab === 'items'" class="grid grid-cols-12 gap-5">
      <ItemGrid
        v-model:sorting="sortingModel"
        class="col-span-5"
        :items="userItems"
        :loading="loadingUserItems"
        :sorting-config
        :with-pagination="false"
      >
        <template #item="userItem">
          <CharacterInventoryItemCard
            v-on-long-press="[() => !dragging && onQuickEquip(userItem), { delay: 500 }]"
            class="cursor-grab"
            :user-item
            :user-id="user!.id"
            :equipped="equippedItemIds.includes(userItem.id)"
            :not-meet-requirement="validateItemNotMeetRequirement(userItem.item, characteristics)"
            :lender="userItem.clanArmoryLender?.user || null"
            draggable="true"
            @dragstart="onDragStart(userItem)"
            @dragend="onDragEnd()"
            @click="(e: PointerEvent) => onClickItem(e, userItem)"
          />
        </template>

        <template #item-detail="{ item: openedItem, compareItemsResult }">
          <template v-for="userItem in userItems.filter(ui => ui.id === openedItem.additionalId)" :key="userItem.id">
            <ItemDetail
              :item="userItem.item"
              :compare-result="compareItemsResult.find(cr => cr.type === userItem.item.type)?.compareResult"
            />
          </template>
        </template>
      </ItemGrid>

      <div
        :style="{ top: `calc(${mainHeaderHeight}px + 1rem)` }"
        class="sticky col-span-5 space-y-3 self-start"
      >
        <CharacterInventoryDoll
          :character-characteristics="characteristics"
          :equipped-items="equippedItemsBySlot"
          :items-stats-overall="itemsOverallStats"
          @item-click="(e, userItem, slot) => onClickItem(e, userItem, slot)"
          @un-equip="onQuickUnEquip"
        />

        <UCard variant="soft" :ui="{ body: 'flex items-center justify-between gap-4 text-sm text-muted' }">
          {{ $t('captain.preset.sharedItems') }}
          <UiKbdCombination
            class="shrink-0"
            :keys="[$t('shortcuts.keys.ctrl'), $t('shortcuts.keys.lmb')]"
            :label="$t('shortcuts.hints.equip')"
          />
        </UCard>
      </div>

      <div
        :style="{ top: `calc(${mainHeaderHeight}px + 1rem)` }"
        class="sticky col-span-2 self-start"
      >
        <CharacterStats :characteristics :items-overall-stats :health-points>
          <template #leading>
            <UiSimpleTableRow
              :label="$t('captain.preset.size.title')"
              :value="`×${$n(multiplier, 'decimal')}`"
              :tooltip="{ title: $t('captain.preset.size.title'), description: $t('captain.preset.size.desc') }"
            />
          </template>
        </CharacterStats>
      </div>
    </div>

    <div v-else class="statsGrid mx-auto grid max-w-4xl items-start gap-6">
      <CharacterCharacteristicsBuilder
        :get-characteristic-state
        :characteristics
        :convert-attributes-to-skills-state="{ disabled: !canConvertAttributesToSkills }"
        :convert-skills-to-attributes-state="{ disabled: !canConvertSkillsToAttributes }"
        @input-with-auto-clamp="onInputWithAutoClamp"
        @convert-attributes-to-skills="convertCharacteristics(CHARACTERISTIC_CONVERSION.AttributesToSkills)"
        @convert-skills-to-attributes="convertCharacteristics(CHARACTERISTIC_CONVERSION.SkillsToAttributes)"
        @fill-field="onFillField"
        @reset-field="onResetField"
      />

      <CharacterStats
        style="grid-area: stats"
        :characteristics
        :items-overall-stats
        :health-points
      >
        <template #leading>
          <UiSimpleTableRow
            :label="$t('captain.preset.size.title')"
            :value="`×${$n(multiplier, 'decimal')}`"
            :tooltip="{ title: $t('captain.preset.size.title'), description: $t('captain.preset.size.desc') }"
          />
        </template>
      </CharacterStats>
    </div>

    <div
      class="
        sticky bottom-0 left-0 z-20 flex w-full items-center justify-center gap-4 py-3
        backdrop-blur-sm
      "
    >
      <CaptainAutoSaveStatus :status :has-unsaved-characteristics="areCharacteristicsDirty" />

      <AppConfirmActionPopover :title="$t('captain.preset.delete.title')" @confirm="onDelete">
        <UButton
          color="error"
          variant="outline"
          size="xl"
          icon="i-lucide-trash-2"
          :label="$t('action.delete')"
        />
        <template #description-content>
          {{ $t('captain.preset.delete.desc') }}
        </template>
      </AppConfirmActionPopover>

      <template v-if="tab === 'characteristics'">
        <UButton
          color="neutral"
          variant="outline"
          size="xl"
          icon="crpg:reset"
          :label="$t('action.reset')"
          @click="resetBuild"
        />

        <UButton
          size="xl"
          icon="crpg:check"
          :disabled="!isChangeValid || (!areCharacteristicsDirty && status !== 'failed')"
          :label="$t('action.save')"
          data-aq-captain-save-characteristics
          @click="onSaveCharacteristics"
        />
      </template>
    </div>
  </div>
</template>

<style lang="css" scoped>
.statsGrid {
  grid-template-areas:
    'attributes skills stats'
    'weaponProficiencies skills stats';
  grid-template-columns: 1fr 1fr 1fr;
  grid-template-rows: auto auto auto;
}
</style>
