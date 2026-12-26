import React from "react"
import { Button, Popconfirm, Tooltip, theme } from "antd"
import { DeleteOutlined, DeleteTwoTone } from "@ant-design/icons"
import { useFeedDelete } from "hooks"
import type { Feed } from "models"

export type FeedDeleteActionProps = {
	feed: Feed
	iconOnly?: boolean
}

export const FeedDeleteButton: React.FC<FeedDeleteActionProps> = ({ feed, iconOnly: iconOnly }) => {
	const { token } = theme.useToken()
	const [onDelete, deleteContext] = useFeedDelete(feed)

	return (
		<>
			{deleteContext}
			<Tooltip title="Remove feed">
				<Popconfirm
					title="Delete the feed"
					description="Are you sure you want to delete this feed and all its items?"
					onConfirm={onDelete}
					okText="Delete"
				>
					{!iconOnly ? (
						<Button danger htmlType="button" icon={<DeleteOutlined />}>
							Delete
						</Button>
					) : (
						<DeleteTwoTone twoToneColor={token.colorError} onClick={(e) => e.stopPropagation()} />
					)}
				</Popconfirm>
			</Tooltip>
		</>
	)
}
