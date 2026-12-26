import { AccountInfo, Configuration, IPublicClientApplication } from "@azure/msal-browser"

// CD artifacts are tenant-neutral. Only public registration IDs come from the API.
async function clientConfig(): Promise<{ clientId: string; tenantId: string; scope: string }> {
	if (import.meta.env.MODE !== "production") {
		return {
			clientId: import.meta.env.VITE_CLIENT_ID,
			tenantId: import.meta.env.VITE_TENANT_ID,
			scope: import.meta.env.VITE_API_SCOPE
		}
	}
	const response = await fetch("/api/client-config", { cache: "no-store" })
	if (!response.ok) throw new Error("Could not load sign-in configuration")
	return response.json()
}

const config = await clientConfig()

export const msalConfig: Configuration = {
	auth: {
		clientId: config.clientId,
		authority: `https://login.microsoftonline.com/${config.tenantId}`,
		redirectUri: `${window.location.origin}/redirect.html`
	},
	cache: {
		cacheLocation: "sessionStorage"
	}
}

export const loginRequest = {
	scopes: [config.scope]
}

export const getToken = async (instance: IPublicClientApplication, accounts: AccountInfo[]) => {
	const request = {
		...loginRequest,
		account: accounts[0]
	}

	try {
		const response = await instance.acquireTokenSilent(request)
		return response.accessToken
	} catch (e) {
		console.error(e)
		await instance.acquireTokenRedirect(request)
		return undefined
	}
}