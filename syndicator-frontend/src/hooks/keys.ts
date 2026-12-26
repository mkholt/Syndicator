export type ItemFilters = {
	filter?: "unread" | "starred"
	feedId?: string
	tagId?: string
	search?: string
	startAt?: string
}

// Each signed-in account owns a separate QueryClient (including its mutation queue).
export const keys = {
	feeds: ["feeds"],
	tags: ["tags"],
	marks: ["marks"],
	items: ["items"],
	list: (filters: ItemFilters) => ["items", filters]
} as const
