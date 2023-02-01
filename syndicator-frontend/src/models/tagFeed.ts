import { Item } from "models"

export interface TagFeed {
	id: number
	name: string
	items: Item[]
}