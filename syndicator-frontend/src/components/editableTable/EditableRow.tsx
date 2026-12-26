import React from "react"
import { Form } from "antd"
import { EditableContext } from "hooks"

export type EditableRowProps = {
	index: number
}

export const EditableRow = ({ index, ...props }: EditableRowProps) => {
	const [ form ] = Form.useForm()

	return (
		<Form form={form} component={false}>
			<EditableContext.Provider value={form}>
				<tr data-index={index} {...props} />
			</EditableContext.Provider>
		</Form>
	)
}