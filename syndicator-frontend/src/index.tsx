import React from "react"
import ReactDOM from "react-dom/client"
import { PublicClientApplication } from "@azure/msal-browser"
import { MsalProvider } from "@azure/msal-react"
import { msalConfig } from "lib/auth"
import { createBrowserRouter, RouterProvider } from "react-router-dom"
import { routes } from "./router"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"

const rootElm = document.getElementById("root")
if (!rootElm) throw Error("Could not find root element")

const msalInstance = new PublicClientApplication(msalConfig)
const queryClient = new QueryClient()

const router = createBrowserRouter(routes)

const root = ReactDOM.createRoot(rootElm)
root.render(
	<React.StrictMode>
		<MsalProvider instance={msalInstance}>
			<QueryClientProvider client={queryClient}>
				<RouterProvider router={router} />
			</QueryClientProvider>
		</MsalProvider>
	</React.StrictMode>
)
