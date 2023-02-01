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
	feed: {
		id: number
		name: string
		tags: {
			id: number
			name: string
			color: string
		}[]
	}
}
