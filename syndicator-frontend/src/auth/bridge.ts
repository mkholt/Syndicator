import { broadcastResponseToMainFrame } from '@azure/msal-browser/redirect-bridge'

// Dedicated popup callback: don't start React, the router or another login here.
broadcastResponseToMainFrame().catch(() => {
	document.body.textContent = 'Sign-in failed. Close this window and try again.'
})
