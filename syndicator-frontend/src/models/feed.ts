import { Item, Tag } from "models"

export interface Feed {
	id: number
	name: string
	url: string
	unreadCount: number
	starredCount: number
	itemCount: number
	hasIcon: boolean
	items: Item[]
	tags: Tag[]
}