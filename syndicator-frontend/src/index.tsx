import "./index.css"
import React from "react"
import ReactDOM from "react-dom/client"
import { PublicClientApplication } from "@azure/msal-browser"
import { MsalProvider, useMsal } from "@azure/msal-react"
import { msalConfig } from "lib/auth"
import { createBrowserRouter, RouterProvider } from "react-router-dom"
import { routes } from "./router"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"

const rootElm = document.getElementById("root")
if (!rootElm) throw Error("Could not find root element")

const msalInstance = new PublicClientApplication(msalConfig)

const router = createBrowserRouter(routes)

function AccountCache() {
	const [client] = React.useState(() => new QueryClient({defaultOptions: {queries: {retry: 1, networkMode: "always"}, mutations: {networkMode: "always"}}}))
	React.useEffect(() => () => client.clear(), [client])
	return <QueryClientProvider client={client}><RouterProvider router={router} /></QueryClientProvider>
}

function Session() {
	const { accounts, instance } = useMsal()
	const account = accounts.length ? instance.getActiveAccount() ?? accounts[0] : undefined
	return <AccountCache key={`${account?.homeAccountId}:${account?.tenantId}`} />
}

const root = ReactDOM.createRoot(rootElm)
root.render(
	<React.StrictMode>
		<MsalProvider instance={msalInstance}>
			<Session />
		</MsalProvider>
	</React.StrictMode>
)
