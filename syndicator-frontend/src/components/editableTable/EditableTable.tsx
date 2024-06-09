import React, { useState } from "react"
import { Button, Table } from "antd"
import { EditableRow } from "./EditableRow"
import { EditableCell } from "./EditableCell"
import { editableRow } from "./index.module.css"

type TableProps = Parameters<typeof Table>[0]
type ColumnTypes = Exclude<TableProps["columns"], undefined>
export type EditableColumnType<TItem> = (ColumnTypes[number] & { editable?: boolean; dataIndex: keyof TItem })

export type EditableTableProps<TItem> = {
	columns: EditableColumnType<TItem>[]
	data: TItem[]
}

type KeyedItem = {
	key: React.Key
}

export const EditableTable = <TItem extends KeyedItem>({ columns: defaultColumns, data }: EditableTableProps<TItem>) => {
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
		// const newData: TItem = {
		// 	key: count,
		// 	name: `Edward King ${count}`,
		// 	age: '32',
		// 	address: `London, Park Lane no. ${count}`,
		// }
		// setDataSource([...dataSource, newData])
		// setCount(count + 1)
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
				editable: col.editable,
				dataIndex: col.dataIndex,
				title: col.title,
				handleSave,
			}),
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
				bordered
				dataSource={dataSource}
				columns={columns as ColumnTypes}
			/>
		</div>
	)
}