import React from "react"
import type { BaseTag, TagCreate } from "models"
import { Button, ColorPicker, Form, FormProps, Input, Space, Typography } from "antd"
import { DeleteOutlined, SaveOutlined, UndoOutlined } from "@ant-design/icons"

const EditableContext = React.createContext<FormInstance<TagCreate> | null>(null)

export type TagFormProps = {
	tag: BaseTag
}

export const TagForm = ({ tag }: TagFormProps) => {
	const [ form ] = Form.useForm<TagCreate>()

	const values = React.useMemo(() => ({
		"name": tag.name,
		"color": tag.color
	}), [tag])

	const formProps: FormProps<TagCreate> = {
		labelCol: { span: 3 },
		wrapperCol: { span: 16 }
	}

	return (
		<>
			<Form {...formProps} form={form} initialValues={values}>
				<Form.Item name="name" label="Name" rules={[{ required: true, message: "Please enter tag name" }]}>
					<Input />
				</Form.Item>

				<Form.Item name="color" label="Color" rules={[{ required: true, message: "Please select a color" }]}>
					<ColorPicker />
				</Form.Item>

				<Form.Item wrapperCol={{ offset: 3, span: 16 }}>
					<Space>
						<Button type="primary" htmlType="submit" icon={<SaveOutlined />}>
							Update
						</Button>
						<Button htmlType="button" onClick={() => form.resetFields()} icon={<UndoOutlined />}>
							Reset
						</Button>
						<Button onClick={() => alert("Delete")} icon={<DeleteOutlined />}>
							Delete
						</Button>
					</Space>
				</Form.Item>
			</Form>
		</>
	)
}