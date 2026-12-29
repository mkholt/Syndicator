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
			{ path: "articles/:itemId?", handle: "inlineMenu", element: <AllItems /> },
			{
				path: "/",
				loader: () => redirect("/unread")
			},
			{
				path: "unread",
				handle: "inlineMenu",
				element: <UnreadItems />
			},
			{
				path: "starred",
				handle: "inlineMenu",
				element: <StarredItems />
			},
			{
				path: "tag/edit",
				lazy: async () => ({ Component: (await import("routes/TagEditor")).TagEditor })
			},
			{
				path: "tag/:id",
				handle: "inlineMenu",
				element: <Tag />
			},
			{
				path: "feed/edit",
				handle: "inlineMenu",
				lazy: async () => ({ Component: (await import("routes/FeedEditor")).FeedEditor })
			},
			{
				path: "feed/:id",
				handle: "inlineMenu",
				element: <Feed />
			}
		]
	}
]
