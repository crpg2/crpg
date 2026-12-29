import type { CaptainFormation, CaptainPreset } from '~/models/captain'

import { getAsyncData, refreshAsyncData, useAsyncDataCustom } from '~/composables/utils/use-async-data-custom'
import { CAPTAIN_QUERY_KEYS } from '~/queries'
import { getCaptainFormations, getCaptainPresets } from '~/services/captain-service'

export const useCaptainPresetsProvider = () => {
  return useAsyncDataCustom(
    () => CAPTAIN_QUERY_KEYS.presets(),
    getCaptainPresets,
    {
      default: () => [],
      immediate: false, // you need to manually request data using await execute()
      poll: false,
    },
  )
}

export const useCaptainFormationsProvider = () => {
  return useAsyncDataCustom(
    () => CAPTAIN_QUERY_KEYS.formations(),
    getCaptainFormations,
    {
      default: () => [],
      immediate: false, // you need to manually request data using await execute()
      poll: false,
    },
  )
}

export const useCaptain = () => {
  const presets = getAsyncData<CaptainPreset[]>(CAPTAIN_QUERY_KEYS.presets())
  const formations = getAsyncData<CaptainFormation[]>(CAPTAIN_QUERY_KEYS.formations())

  return {
    presets,
    refreshPresets: refreshAsyncData(CAPTAIN_QUERY_KEYS.presets()),
    formations,
    refreshFormations: refreshAsyncData(CAPTAIN_QUERY_KEYS.formations()),
  }
}
