import { Feed } from "./feed"

export interface Item {
	ItemId: number
	Datetime: Date
	UpdateTime: Date
	Title: string
	Content: string
	Thumbnail: string
	Icon: string
	Unread: boolean
	Starred: boolean
	Link: string
	Author: string
	FeedId: number
	Feed: Feed
}