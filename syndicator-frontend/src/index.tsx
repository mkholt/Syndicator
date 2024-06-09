import React from "react"
import ReactDOM from "react-dom/client"
// import "./index.css"
import reportWebVitals from "./reportWebVitals"
import { PublicClientApplication } from "@azure/msal-browser"
import { MsalProvider } from "@azure/msal-react"
import { msalConfig } from "lib/auth"
import { createBrowserRouter, redirect, RouterProvider } from "react-router-dom"
import { Layout } from "components"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { Feed, FeedEditor, StarredItems, Tag, TagEditor, UnreadItems } from "routes"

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
				loader: () => redirect("/unread")
			},
			{
				path: "unread",
				element: <UnreadItems />
			},
			{
				path: "starred",
				element: <StarredItems />
			},
			{
				path: "tag/edit",
				element: <TagEditor />
			},
			{
				path: "tag/:id",
				element: <Tag />
			},
			{
				path: "feed/edit",
				element: <FeedEditor />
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
