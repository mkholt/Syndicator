import React from "react"
import { ColorPicker, Form, FormInstance, Input, InputRef } from "antd"
import { useEditableContext } from "hooks"
import { editableCellValueWrap } from "./index.module.css"
import { ColumnTitle } from "antd/es/table/interface"

export type DataTypes = "string" | "number" | "color"

export type EditableCellProps<TItem> = {
	title: ColumnTitle<TItem>;
	editable: boolean;
	children?: React.ReactNode;
	dataIndex: keyof TItem
	record: TItem
	dataType?: DataTypes
	handleSave: (record: TItem) => void;
}

export const EditableCell = <TItem,>({
	title,
	editable,
	children,
	dataIndex,
	record,
	dataType,
	handleSave,
	...restProps
} : EditableCellProps<TItem>) => {
	const [editing, setEditing] = React.useState(dataType === "color")
	const inputRef = React.useRef<InputRef>(null)
	const form = useEditableContext<TItem>()

	React.useEffect(() => {
		if (editing) {
			inputRef.current?.focus()
		}
	}, [editing])

	const toggleEdit = () => {
		setEditing(dataType === "color" || !editing);
		(form as FormInstance<unknown>).setFieldsValue({ [dataIndex]: record[dataIndex] })
	}

	const save = async () => {
		try {
			const values = await form.validateFields()

			console.table(values)

			toggleEdit()
			handleSave({ ...record, ...values })
		} catch (errInfo) {
			console.log("Save failed:", errInfo)
		}
	}

	let childNode = children

	if (editable) {
		if (editing) {
			let inputField: React.ReactNode
			switch (dataType ?? "string") {
			case "number":
				inputField = <Input ref={inputRef} onPressEnter={save} onBlur={save} inputMode="numeric" />
				break
			case "string":
				inputField = <Input ref={inputRef} onPressEnter={save} onBlur={save} />
				break
			case "color":
				inputField = (
					<ColorPicker
						showText
						format="hex"
						onChangeComplete={value => form.setFieldValue(dataIndex, value.toHexString()) }
						onOpenChange={open => !open && save()}
					/>)
				break
			}

			childNode = (
				<Form.Item
					style={{ margin: 0 }}
					name={dataIndex as unknown}
					rules={[
						{
							required: true,
							message: `${title} is required.`,
						}
					]}
					initialValue={record[dataIndex]}
				>
					{inputField}
				</Form.Item>
			)
		} else {
			childNode = (
				<div className={editableCellValueWrap} style={{ paddingRight: 24 }} onClick={toggleEdit}>
					{getDisplayValue(dataType ?? "string", children)}
				</div>
			)
		}
	}

	return <td {...restProps}>
		{childNode}
		FieldValue: {JSON.stringify(record[dataIndex])}
	</td>
}

function getDisplayValue(dataType: DataTypes, value: React.ReactNode) {
	if (dataType === "color") {
		return <ColorPicker value={value as string} disabled showText format="hex" />
	}

	return value
}