import { AccountInfo, Configuration, IPublicClientApplication } from "@azure/msal-browser"

export const msalConfig: Configuration = {
	auth: {
		clientId: import.meta.env.VITE_CLIENT_ID,
		authority: `https://login.microsoftonline.com/${import.meta.env.VITE_TENANT_ID}`,
		redirectUri: `${window.location.origin}/redirect.html`
	},
	cache: {
		cacheLocation: "sessionStorage"
	}
}

export const loginRequest = {
	scopes: [import.meta.env.VITE_API_SCOPE]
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