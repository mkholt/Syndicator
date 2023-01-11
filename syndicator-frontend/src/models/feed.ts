import { Item } from "./item"
import { Tag } from "./tag"

export interface Feed {
	id: number
	user: string
	name: string
	url: string
	itemCount: number
	items: Item[]
	tags: Tag[]
}