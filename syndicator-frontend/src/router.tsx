import React from "react"
import { redirect, type RouteObject } from "react-router-dom"
import { SettingsPage } from "routes/SettingsPage"
import { Layout } from "components"
import { AllItems, Feed, StarredItems, Tag, UnreadItems } from "routes"

export const routes: RouteObject[] = [
	{
		element: <Layout />,
		children: [
			{ path: "settings", element: <SettingsPage /> },
			{ path: "articles/:itemId?", handle: "reader", element: <AllItems /> },
			{
				path: "/",
				loader: () => redirect("/unread")
			},
			{
				path: "unread",
				handle: "reader",
				element: <UnreadItems />
			},
			{
				path: "starred",
				element: <StarredItems />
			},
			{
				path: "tag/edit",
				lazy: async () => ({ Component: (await import("routes/TagEditor")).TagEditor })
			},
			{
				path: "tag/:id",
				handle: "reader",
				element: <Tag />
			},
			{
				path: "feed/edit",
				lazy: async () => ({ Component: (await import("routes/FeedEditor")).FeedEditor })
			},
			{
				path: "feed/:id",
				handle: "reader",
				element: <Feed />
			}
		]
	}
]
