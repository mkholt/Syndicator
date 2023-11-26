import React from "react"
import { Feed, FeedCreate, type Tag as TagType } from "models"
import { FeedDeleteButton, FeedIcon, FeedSyncButton, SyncStatus } from "components"
import { Button, Form, type FormInstance, FormProps, Input, Select, Space, Tag } from "antd"
import { useTags, useToken } from "hooks"
import type { CustomTagProps } from "rc-select/lib/BaseSelect"
import { SaveOutlined, UndoOutlined } from "@ant-design/icons"

type FullProps = {
	feed: Feed
	onFinish: (feedId: number, values: FeedCreate) => void
}

export type FeedFormProps = 
	| { mode: "compact" }
	| { mode: "full" } & FullProps

export type FeedFormRef = FormInstance<FeedCreate>

export const FeedForm = React.forwardRef(function FeedForm(props: FeedFormProps, ref: React.ForwardedRef<FeedFormRef>) {
	const [ token ] = useToken()
	const { data: tags } = useTags(token)

	const [ form ] = Form.useForm<FeedCreate>()
	React.useImperativeHandle(ref, () => form, [form])

	const feed = props.mode == "full" ? props.feed : undefined

	const values = React.useMemo(() => feed ? ({
		"name": feed.name,
		"url": feed.url,
		"tags": feed.tags.map(t => t.name)
	}) : ({}), [feed])

	const tagOptions = React.useMemo(() => tags?.map(t => ({
		value: t.name,
		label: t.name
	})), [tags])

	const formProps: FormProps<FeedCreate> = props.mode == "full" ? {
		labelCol: { span: 3 },
		wrapperCol: { span: 16 },
		onFinish: v => props.onFinish(props.feed.id, v)
	} : { layout: "vertical" }

	return (
		<>
			<Form {...formProps} form={form} initialValues={values}>
				<Form.Item name="name" label="Name" rules={[{ required: true, message: "Please enter feed name" }]}>
					<Input />
				</Form.Item>

				<Form.Item name="url" label="URL" rules={[{ required: true, message: "Please enter feed URL" }, { type: "url" }]}>
					<Input />
				</Form.Item>

				<Form.Item name="tags" label="Tags">
					<Select mode="tags" options={tagOptions} tagRender={onRenderTag(tags ?? [])} />
				</Form.Item>

				{props.mode === "full" ? (
					<Form.Item label="Icon">
						<FeedIcon feed={props.feed} iconSize={32} />
					</Form.Item>
				) : (<></>)}

				{props.mode === "full" ? (
					<Form.Item wrapperCol={{ offset: 3, span: 16 }}>
						<SyncStatus status={props.feed.status} />
					</Form.Item>
				) : (<></>)}

				{props.mode === "full" ? (
					<Form.Item wrapperCol={{ offset: 3, span: 16 }}>
						<Space>
							<Button type="primary" htmlType="submit" icon={<SaveOutlined />}>
								Update
							</Button>
							<Button htmlType="button" onClick={() => form.resetFields()} icon={<UndoOutlined />}>
								Reset
							</Button>
							<FeedSyncButton feed={props.feed} />
							<FeedDeleteButton feed={props.feed} />
						</Space>
					</Form.Item>
				) : (<></>)}
			</Form>
		</>
	)
})

// eslint-disable-next-line react/display-name
const onRenderTag = (tags: TagType[]) => ({ label, value, closable, onClose }: CustomTagProps) => {
	const onPreventMouseDown = (event: React.MouseEvent<HTMLSpanElement>) => {
		event.preventDefault()
		event.stopPropagation()
	}

	const color = tags?.find(t => t.name === value)?.color

	return (
		<Tag
			onMouseDown={onPreventMouseDown}
			closable={closable}
			onClose={onClose}
			style={{ marginRight: 3 }}
			color={color}
		>
			{label}
		</Tag>
	)
}