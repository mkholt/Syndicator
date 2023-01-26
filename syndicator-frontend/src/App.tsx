import React from "react"
import { createBrowserRouter, RouterProvider } from "react-router-dom"
import Layout from "./components/Layout"
import { Feed } from "./models/feed"
import Items from "./routes/Items"
import TagItems, { TagItemLoader } from "./routes/TagItems"

const App = () => {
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
					path: "tag/:tagId",
					loader: TagItemLoader,
					element: <TagItems />
				}
			]
		}
	])

	return (
		<>
			<RouterProvider router={router} />
		</>
	)
}

export default App

function renderForecastsTable(feeds: Feed[]) {
	return (
		<table className='table table-striped' aria-labelledby="tabelLabel">
			<thead>
				<tr>
					<th>Name</th>
					<th>URL</th>
					<th>Items</th>
					<th>Tags</th>
				</tr>
			</thead>
			<tbody>
				{feeds.map(feed =>
					<tr key={feed.id}>
						<td>{feed.name}</td>
						<td>{feed.url}</td>
						<td>{feed.unreadCount} / {feed.itemCount}</td>
						<td>{feed.tags?.join(", ")}</td>
					</tr>
				)}
			</tbody>
		</table>
	)
}