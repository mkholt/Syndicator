import React from "react"
import { Space } from "antd"
import type { BaseTag } from "models"
import { TagTwoTone } from "@ant-design/icons"

export type TagHeaderProps = {
	tag: BaseTag
}

export const TagHeader: React.FC<TagHeaderProps> = ({ tag }) => (
	<Space>
		<TagTwoTone twoToneColor={tag.color} />
		{tag.name}
	</Space>
)
