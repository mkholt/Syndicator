import { WebhookButton } from "./WebhookButton"
import React from "react"
import { Feed, FeedCreate, type BaseTag } from "models"
import { FeedDeleteButton } from "./FeedDeleteButton"
import { FeedIcon, FeedSyncButton, SyncStatus } from "components"
import { Button, Form, type FormInstance, FormProps, Input, Select, type SelectProps, Space, Tag } from "antd"
import { useTags } from "hooks"
import { SaveOutlined, UndoOutlined } from "@ant-design/icons"

type CustomTagProps = Parameters<NonNullable<SelectProps["tagRender"]>>[0]

type FullProps = {
	feed: Feed
	onFinish: (feedId: number, values: FeedCreate) => void
}

export type FeedFormProps = 
	| { mode: "compact", form: FormInstance<FeedCreate> }
	| { mode: "full" } & FullProps

export const FeedForm = (props: FeedFormProps) => {
	const { data: tags } = useTags()

	const [ form ] = Form.useForm<FeedCreate>()

	const feed = props.mode == "full" ? props.feed : undefined

	const values = React.useMemo(() => feed ? ({
		"name": feed.name,
		"url": feed.url,
		"tags": feed.tags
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
			<Form {...formProps} form={props.mode === "compact" ? props.form : form} initialValues={values}>
				<Form.Item name="name" label="Name" rules={[{ required: true, message: "Please enter feed name" }]}>
					<Input />
				</Form.Item>

				{feed?.url === null ? (
					<Form.Item label="Webhook"><WebhookButton feedId={feed.id} /></Form.Item>
				) : (
					<Form.Item name="url" label="URL" rules={[{ required: true, message: "Please enter feed URL" }, { type: "url" }]}>
						<Input />
					</Form.Item>
				)}

				<Form.Item name="tags" label="Tags">
					<Select mode="tags" options={tagOptions} tagRender={onRenderTag(tags ?? [])} />
				</Form.Item>

				{props.mode === "full" && props.feed.url !== null && <>
					<Form.Item label="Icon">
						<FeedIcon feed={props.feed} iconSize={32} />
					</Form.Item>
					<Form.Item wrapperCol={{ offset: 3, span: 16 }}>
						<SyncStatus status={props.feed.status} />
					</Form.Item>
				</>}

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
}

const onRenderTag = (tags: BaseTag[]) => ({ label, value, closable, onClose }: CustomTagProps) => {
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