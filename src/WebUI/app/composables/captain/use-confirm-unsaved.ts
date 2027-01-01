import { onBeforeRouteLeave } from 'vue-router'

import { LazyCaptainUnsavedDialog } from '#components'
import { useOverlay } from '#imports'

/** Asks the player before leaving the page with changes that aren't saved. */
export const useConfirmUnsaved = (hasUnsavedChanges: () => boolean) => {
  const dialog = useOverlay().create(LazyCaptainUnsavedDialog)
  onBeforeRouteLeave(async () => !hasUnsavedChanges() || Boolean(await dialog.open()))
}
