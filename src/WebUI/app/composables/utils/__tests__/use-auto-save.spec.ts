import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick, ref } from 'vue'

import { useAutoSave } from '../use-auto-save'

const routeLeave = vi.hoisted(() => ({ handler: null as null | (() => Promise<void>) }))
vi.mock('vue-router', () => ({
  onBeforeRouteLeave: (handler: () => Promise<void>) => {
    routeLeave.handler = handler
  },
}))

const setup = () => {
  const value = ref(0)
  const saved = ref(0)
  const requests: { value: number, succeed: () => void, fail: () => void }[] = []
  const onError = vi.fn(() => {
    value.value = saved.value
  })
  const autoSave = useAutoSave(value, {
    saved,
    save: newValue => new Promise<void>((resolve, reject) => {
      requests.push({
        value: newValue,
        succeed: () => {
          saved.value = newValue
          resolve()
        },
        fail: () => reject(new Error('refused')),
      })
    }),
    onError,
  })
  const change = async (newValue: number) => {
    value.value = newValue
    await nextTick()
  }
  return { ...autoSave, value, requests, onError, change }
}

describe('useAutoSave', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('saves once after several quick changes', async () => {
    const { change, requests, isSaving } = setup()

    await change(1)
    await change(2)
    expect(requests).toHaveLength(0)

    await vi.advanceTimersByTimeAsync(500)
    expect(requests.map(r => r.value)).toEqual([2])
    expect(isSaving.value).toBe(true)

    requests[0]!.succeed()
    await vi.advanceTimersByTimeAsync(0)
    expect(isSaving.value).toBe(false)
  })

  it('sends changes made during a request after it', async () => {
    const { change, requests } = setup()

    await change(1)
    await vi.advanceTimersByTimeAsync(500)
    await change(2)
    await vi.advanceTimersByTimeAsync(500)
    expect(requests.map(r => r.value)).toEqual([1])

    requests[0]!.succeed()
    await vi.advanceTimersByTimeAsync(0)
    expect(requests.map(r => r.value)).toEqual([1, 2])
  })

  it('does not save what is already saved', async () => {
    const { change, requests } = setup()

    await change(1)
    await change(0)
    await vi.advanceTimersByTimeAsync(500)
    expect(requests).toHaveLength(0)
  })

  it('goes back to the saved value when the API refuses the new one', async () => {
    const { change, value, requests, onError } = setup()

    await change(1)
    await vi.advanceTimersByTimeAsync(500)
    requests[0]!.fail()
    await vi.advanceTimersByTimeAsync(1000)

    expect(onError).toHaveBeenCalledOnce()
    expect(value.value).toBe(0)
    expect(requests).toHaveLength(1)
  })

  it('tells who saves right away that it failed', async () => {
    const { change, flush, requests } = setup()

    await change(1)
    const saving = expect(flush()).rejects.toThrow('refused')
    requests[0]!.fail()
    await saving
  })

  it('saves before leaving the page', async () => {
    const { change, requests } = setup()

    await change(1)
    const leaving = routeLeave.handler!()
    expect(requests.map(r => r.value)).toEqual([1])

    requests[0]!.succeed()
    await leaving
  })
})
