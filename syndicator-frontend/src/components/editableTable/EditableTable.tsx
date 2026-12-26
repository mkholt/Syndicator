import React, { useState } from "react"
import { Button, Table } from "antd"
import { EditableRow } from "./EditableRow"
import { DataTypes, EditableCell, EditableCellProps } from "./EditableCell"
import { editableRow } from "./index.module.css"
import { AnyObject } from "antd/es/_util/type"

type TableProps<TItem extends KeyedItem> = Parameters<typeof Table<TItem>>[0]
type ColumnTypes<TItem extends KeyedItem> = Exclude<TableProps<TItem>["columns"], undefined>
export type EditableColumnType<TItem extends KeyedItem> = (ColumnTypes<TItem>[number] & {
	editable?: boolean
	dataIndex: keyof TItem
	dataType?: DataTypes
})

export type EditableTableProps<TItem extends KeyedItem> = {	
	columns: EditableColumnType<TItem>[]
	data: TItem[]
	empty: () => TItem
	onSave: (itm: TItem) => void
}

type KeyedItem = AnyObject & {
	key: React.Key
}

export const EditableTable = <TItem extends KeyedItem>({ columns: defaultColumns, data, empty, onSave }: EditableTableProps<TItem>) => {
	const [dataSource, setDataSource] = useState<TItem[]>(data)

	// const handleDelete = (key: React.Key) => {
	// 	const newData = dataSource.filter((item) => item.key !== key)
	// 	setDataSource(newData)
	// }

	// const defaultColumns: (ColumnTypes[number] & { editable?: boolean; dataIndex: string })[] = [
	// 	{
	// 		title: "name",
	// 		dataIndex: "name",
	// 		width: "30%",
	// 		editable: true,
	// 	},
	// 	{
	// 		title: "age",
	// 		dataIndex: "age",
	// 	},
	// 	{
	// 		title: "address",
	// 		dataIndex: "address",
	// 	},
	// 	{
	// 		title: "operation",
	// 		dataIndex: "operation",
	// 		render: (_, record: { key: React.Key }) =>
	// 			dataSource.length >= 1 ? (
	// 				<Popconfirm title="Sure to delete?" onConfirm={() => handleDelete(record.key)}>
	// 					<a>Delete</a>
	// 				</Popconfirm>
	// 			) : null,
	// 	},
	// ]

	const handleAdd = () => {
		setDataSource([...dataSource, empty()])
	}

	const handleSave = (row: TItem) => {
		const newData = [...dataSource]
		const index = newData.findIndex((item) => row.key === item.key)
		const item = newData[index]
		newData.splice(index, 1, {
			...item,
			...row,
		})
		setDataSource(newData)
		onSave(row)
	}

	const components = {
		body: {
			row: EditableRow,
			cell: EditableCell,
		},
	}

	const columns = defaultColumns.map((col) => {
		if (!col.editable) {
			return col
		}
		return {
			...col,
			onCell: (record: TItem) => ({
				record,
				editable: col.editable ?? false,
				dataIndex: col.dataIndex,
				title: col.title,
				dataType: col.dataType,
				handleSave,
			} satisfies EditableCellProps<TItem>),
		}
	})

	return (
		<div>
			<Button onClick={handleAdd} type="primary" style={{ marginBottom: 16 }}>
				Add a row
			</Button>
			<Table
				components={components}
				rowClassName={() => editableRow}
				dataSource={dataSource}
				columns={columns as ColumnTypes<TItem>}
				bordered
			/>
		</div>
	)
}