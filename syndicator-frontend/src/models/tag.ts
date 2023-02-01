import { Item } from "models"

export interface Tag {
	id: number
	name: string
	color: string
	feeds: {
		id: number
		name: string
		items: Item[]
	}[]
}