import { Item, Tag } from "models"

export interface Feed {
	id: number
	user: string
	name: string
	url: string
	icon: string
	unreadCount: number
	itemCount: number
	items: Item[]
	tags: Tag[]
}