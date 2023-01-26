import { Feed } from "models"

export interface Item {
	itemId: number
	datetime: Date
	updateTime: Date
	title: string
	content: string
	thumbnail: string
	icon: string
	unread: boolean
	starred: boolean
	link: string
	author: string
	feedId: number
	feed: Feed
}