import React from "react"
import { TagsOutlined } from "@ant-design/icons"
import { Button, Spin } from "antd"
import { useMutation, useQueryClient } from "@tanstack/react-query"
import { useTags } from "hooks"
import { keys } from "hooks/keys"
import { useApi } from "lib"
import { BaseTag } from "models"
import { EditableTable, TagRow } from "components/editableTable"
import { PageLayout, PageHeader } from "components"

export const TagEditor = () => {
	const api = useApi()
	const tags = useTags()
	const client = useQueryClient()
	const write = useMutation({
		mutationFn: async ({ row, remove }: { row: TagRow; remove?: boolean }) => {
			const body = { name: row.name.trim(), color: row.color.trim() }
			if (row.draft) return api<BaseTag>({ path: "tags", method: "POST", body })
			const path = `tags/${row.id}`
			if (remove) {
				await api({ path, method: "DELETE" })
				return null
			}
			await api({ path, method: "PATCH", body })
			return { id: row.id, ...body }
		},
		onSuccess: async (saved, { row }) => {
			await client.cancelQueries({ queryKey: keys.tags })
			client.setQueryData<BaseTag[]>(keys.tags, (tags = []) => {
				if (!saved) return tags.filter((t) => t.id !== row.id)
				return tags.some((t) => t.id === saved.id) ? tags.map((t) => (t.id === saved.id ? saved : t)) : [...tags, saved]
			})
			void client.invalidateQueries()
		}
	})
	return (
		<PageLayout header={<PageHeader icon={<TagsOutlined />}>Edit tags</PageHeader>}>
			{tags.isPending ? (
				<Spin />
			) : !tags.data ? (
				<Button onClick={() => tags.refetch()}>Retry loading tags</Button>
			) : (
				<EditableTable data={tags.data} write={write.mutateAsync} />
			)}
		</PageLayout>
	)
}
