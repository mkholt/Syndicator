import React from "react"
import ReactDOM from "react-dom/client"
import "./index.css"
import reportWebVitals from "./reportWebVitals"
import { PublicClientApplication } from "@azure/msal-browser"
import { MsalProvider } from "@azure/msal-react"
import { msalConfig } from "auth"
import { createBrowserRouter, LoaderFunctionArgs, RouterProvider } from "react-router-dom"
import { Layout } from "components"
import { FeedItems, Items, TagItems } from "routes"

const rootElm = document.getElementById("root")
if (!rootElm) throw Error("Could not find root element")

const msalInstance = new PublicClientApplication(msalConfig)

const Loader = ({ params }: LoaderFunctionArgs) => {
	return [params.id ?? ""]
}

const router = createBrowserRouter([
	{
		element: <Layout />,
		children: [
			{
				path: "/",
				element: <Items />
			},
			{
				path: "unread",
				element: <Items unread />
			},
			{
				path: "starred",
				element: <Items starred />
			},
			{
				path: "tag/:id",
				loader: Loader,
				element: <TagItems />
			},
			{
				path: "feed/:id",
				loader: Loader,
				element: <FeedItems />
			}
		]
	}
])

const root = ReactDOM.createRoot(rootElm)
root.render(
	<React.StrictMode>
		<MsalProvider instance={msalInstance}>
			<RouterProvider router={router} />
		</MsalProvider>
	</React.StrictMode>
)

// If you want to start measuring performance in your app, pass a function
// to log results (for example: reportWebVitals(console.log))
// or send to an analytics endpoint. Learn more: https://bit.ly/CRA-vitals
reportWebVitals()
