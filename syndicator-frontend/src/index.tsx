import React from "react"
import ReactDOM from "react-dom/client"
import "./index.css"
import reportWebVitals from "./reportWebVitals"
import { PublicClientApplication } from "@azure/msal-browser"
import { MsalProvider } from "@azure/msal-react"
import { msalConfig } from "lib/auth"
import { createBrowserRouter, RouterProvider } from "react-router-dom"
import { Layout } from "components"
import { QueryClient, QueryClientProvider } from "react-query"
import { Feed } from "routes/Feed"
import { Tag } from "routes/Tag"

const rootElm = document.getElementById("root")
if (!rootElm) throw Error("Could not find root element")

const msalInstance = new PublicClientApplication(msalConfig)
const queryClient = new QueryClient()

const router = createBrowserRouter([
	{
		element: <Layout />,
		children: [
			{
				path: "/",
				//element: <ItemList />
			},
			{
				path: "unread",
				//element: <ItemList unread />
			},
			{
				path: "starred",
				//element: <ItemList starred />
			},
			{
				path: "tag/:id",
				element: <Tag />
			},
			{
				path: "feed/:id",
				element: <Feed />
			}
		]
	}
])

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

// If you want to start measuring performance in your app, pass a function
// to log results (for example: reportWebVitals(console.log))
// or send to an analytics endpoint. Learn more: https://bit.ly/CRA-vitals
reportWebVitals()
