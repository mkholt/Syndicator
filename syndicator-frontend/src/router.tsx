import React from "react"
import { redirect, type RouteObject } from "react-router-dom"
import { Layout } from "components"
import { AllItems, Feed, FeedEditor, StarredItems, Tag, TagEditor, UnreadItems } from "routes"

export const routes: RouteObject[] = [
	{
		element: <Layout />,
		children: [
			{ path: "articles", element: <AllItems /> },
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
]
