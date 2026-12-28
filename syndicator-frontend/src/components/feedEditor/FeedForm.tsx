import { selection } from "./FeedEditor.module.css"
import { useRemoteImages } from "../RemoteImages"
import { WebhookButton } from "./WebhookButton"
import React from "react"
import { Feed, FeedCreate, type BaseTag } from "models"
import { FeedDeleteButton } from "./FeedDeleteButton"
import { FeedIcon, FeedSyncButton, SyncStatus } from "components"
import {
	Button,
	Checkbox,
	Form,
	Grid,
	type FormInstance,
	FormProps,
	Input,
	Select,
	type SelectProps,
	Space,
	Switch,
	Tag
} from "antd"
import { useTags } from "hooks"
import { SaveOutlined, UndoOutlined } from "@ant-design/icons"

export type FeedFormValues = FeedCreate & Partial<Pick<Feed, "disabled">>

type CustomTagProps = Parameters<NonNullable<SelectProps["tagRender"]>>[0]

type FullProps = {
	feed: Feed
	onFinish: (feedId: number, values: FeedFormValues) => void
}

export type FeedFormProps = { mode: "compact"; form: FormInstance<FeedFormValues> } | ({ mode: "full" } & FullProps)

function FeedImageTrust({ feedId }: { feedId: number }) {
	const { canTrust, trusted, setFeedTrusted } = useRemoteImages()
	if (!canTrust) return null

	return (
		<Form.Item label="Images" extra="Saved immediately for this account in this browser.">
			<Space>
				<Switch
					aria-label="Trust this feed for remote images"
					checked={trusted.includes(feedId)}
					onChange={(checked) => setFeedTrusted(feedId, checked)}
				/>
				Trust this feed for remote images
			</Space>
		</Form.Item>
	)
}

export const FeedForm = (props: FeedFormProps) => {
	const { data: tags } = useTags()

	const [form] = Form.useForm<FeedFormValues>()

	const feed = props.mode == "full" ? props.feed : undefined

	const values = React.useMemo(
		() =>
			feed
				? {
						name: feed.name,
						url: feed.url,
						tags: feed.tags,
						disabled: feed.disabled
					}
				: {},
		[feed]
	)

	const tagOptions = React.useMemo(
		() =>
			tags?.map((t) => ({
				value: t.name,
				label: t.name
			})),
		[tags]
	)

	const wide = Grid.useBreakpoint().lg
	const offset = wide ? { offset: 3, span: 16 } : undefined
	const formProps: FormProps<FeedFormValues> =
		props.mode == "full"
			? {
					layout: wide ? "horizontal" : "vertical",
					labelCol: wide ? { span: 3 } : undefined,
					wrapperCol: wide ? { span: 16 } : undefined,
					onFinish: (v) => props.onFinish(props.feed.id, v)
				}
			: { layout: "vertical" }

	return (
		<>
			<Form {...formProps} form={props.mode === "compact" ? props.form : form} initialValues={values}>
				{feed && (
					<Form.Item name="name" label="Name" rules={[{ required: true, message: "Please enter feed name" }]}>
						<Input />
					</Form.Item>
				)}

				{feed?.url === null ? (
					<Form.Item label="Webhook">
						<WebhookButton feedId={feed.id} />
					</Form.Item>
				) : (
					<Form.Item
						name="url"
						label="URL"
						rules={[{ required: true, message: "Please enter feed URL" }, { type: "url" }]}
					>
						<Input />
					</Form.Item>
				)}

				{feed?.rootLink && (
					<Form.Item label="Homepage">
						<a href={feed.rootLink} target="_blank" rel="noopener noreferrer">
							{feed.rootLink}
						</a>
					</Form.Item>
				)}

				{!feed && (
					<Form.Item name="name" label="Name (optional)">
						<Input placeholder="Leave blank to use the feed title" />
					</Form.Item>
				)}

				<Form.Item name="tags" label="Tags">
					<Select mode="tags" options={tagOptions} tagRender={onRenderTag(tags ?? [])} />
				</Form.Item>

				{props.mode === "full" && (
					<Form.Item
						name="disabled"
						valuePropName="checked"
						wrapperCol={offset}
						extra="Hide this feed and stop automatic updates. Saved articles and tags are kept."
					>
						<Checkbox>Disable feed</Checkbox>
					</Form.Item>
				)}

				{feed && <FeedImageTrust feedId={feed.id} />}

				{props.mode === "full" && props.feed.url !== null && (
					<>
						<Form.Item label="Icon">
							<FeedIcon feed={props.feed} large />
						</Form.Item>
						<Form.Item wrapperCol={offset}>
							<SyncStatus status={props.feed.status} />
						</Form.Item>
					</>
				)}

				{props.mode === "full" ? (
					<Form.Item wrapperCol={offset}>
						<Space wrap>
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
				) : (
					<></>
				)}
			</Form>
		</>
	)
}

const onRenderTag =
	(tags: BaseTag[]) =>
	({ label, value, closable, onClose }: CustomTagProps) => {
		const onPreventMouseDown = (event: React.MouseEvent<HTMLSpanElement>) => {
			event.preventDefault()
			event.stopPropagation()
		}

		const color = tags?.find((t) => t.name === value)?.color

		return (
			<Tag onMouseDown={onPreventMouseDown} closable={closable} onClose={onClose} className={selection} color={color}>
				{label}
			</Tag>
		)
	}
