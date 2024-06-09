import React from "react"
import { Form, FormInstance, Input, InputRef } from "antd"
import { useEditableContext } from "hooks"
import { editableCellValueWrap } from "./index.module.css"

export type EditableCellProps<TItem> = {
	title: React.ReactNode;
	editable: boolean;
	children: React.ReactNode;
	dataIndex: keyof TItem
	record: TItem
	handleSave: (record: TItem) => void;
}

export const EditableCell = <TItem,>({
	title,
	editable,
	children,
	dataIndex,
	record,
	handleSave,
	...restProps
} : EditableCellProps<TItem>) => {
	const [editing, setEditing] = React.useState(false)
	const inputRef = React.useRef<InputRef>(null)
	const form = useEditableContext<TItem>()

	React.useEffect(() => {
		if (editing) {
			inputRef.current?.focus()
		}
	}, [editing])

	const toggleEdit = () => {
		setEditing(!editing);
		(form as FormInstance<unknown>).setFieldsValue({ [dataIndex]: record[dataIndex] })
	}

	const save = async () => {
		try {
			const values = await form.validateFields()

			toggleEdit()
			handleSave({ ...record, ...values })
		} catch (errInfo) {
			console.log("Save failed:", errInfo)
		}
	}

	let childNode = children

	if (editable) {
		childNode = editing ? (
			<Form.Item
				style={{ margin: 0 }}
				name={dataIndex as unknown}
				rules={[
					{
						required: true,
						message: `${title} is required.`,
					},
				]}
			>
				<Input ref={inputRef} onPressEnter={save} onBlur={save} />
			</Form.Item>
		) : (
			<div className={editableCellValueWrap} style={{ paddingRight: 24 }} onClick={toggleEdit}>
				{children}
			</div>
		)
	}

	return <td {...restProps}>{childNode}</td>
}
