import type { Ref } from 'vue'

import { useDebounceFn } from '@vueuse/core'
import { isEqual, noop } from 'es-toolkit'
import { readonly, ref, watch } from 'vue'
import { onBeforeRouteLeave } from 'vue-router'

const AUTO_SAVE_DELAY = 500

export interface UseAutoSaveOptions<T> {
  /** What the API has. `save` has to update it. */
  saved: Readonly<Ref<T>>
  save: (value: T) => Promise<unknown>
  /** To go back to what is saved. The API client already shows the error. */
  onError: () => void
}

/** Saves a value shortly after it changes, one request at a time, and before leaving the page. */
export const useAutoSave = <T>(value: Readonly<Ref<T>>, { saved, save, onError }: UseAutoSaveOptions<T>) => {
  const isSaving = ref(false)
  let running: Promise<void> | null = null

  const run = async () => {
    isSaving.value = true
    try {
      let sent = value.value
      await save(sent)
      // Changes made during a request are sent after it.
      while (!isEqual(value.value, sent)) {
        sent = value.value
        await save(sent)
      }
    }
    catch (e) {
      onError()
      throw e
    }
    finally {
      running = null
      isSaving.value = false
    }
  }

  /** Saves right away. Fails if the API refuses the value. */
  const flush = async () => {
    if (!running && !isEqual(value.value, saved.value)) {
      running = run()
    }
    await running
  }

  const flushLater = useDebounceFn(() => flush().catch(noop), AUTO_SAVE_DELAY)
  watch(value, () => flushLater())
  onBeforeRouteLeave(() => flush().catch(noop))

  return { flush, isSaving: readonly(isSaving) }
}
