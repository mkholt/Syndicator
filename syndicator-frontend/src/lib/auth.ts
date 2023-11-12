import { AccountInfo, Configuration, IPublicClientApplication } from "@azure/msal-browser"

export const msalConfig: Configuration = {
	auth: {
		clientId: "f5eb546a-3850-4706-b83c-9c5dbb8efec6",
		authority: "https://login.microsoftonline.com/0e43fd9a-4ef0-44fd-80e6-d6de3b2f2b1b/",
		redirectUri: "https://localhost:3000"
	},
	cache: {
		cacheLocation: "sessionStorage"
	}
}

export const loginRequest = {
	scopes: ["api://da9b08df-deb6-4670-9d89-609763af4b13/access_as_user"]
}

export const getToken = async (instance: IPublicClientApplication, accounts: AccountInfo[]) => {
	const request = {
		...loginRequest,
		account: accounts[0]
	}

	try {
		// Silently acquires an access token which is then attached to a request for Microsoft Graph data
		const response = await instance.acquireTokenSilent(request)
		return response.accessToken
	} catch (e) {
		console.error(e)
		await instance.acquireTokenRedirect(request)
		return undefined
	}
}