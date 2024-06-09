import { createContext, useContext } from "react"
import { FormInstance } from "antd"

export const EditableContext = createContext<FormInstance<unknown> | null>(null)
export const useEditableContext = <Values = unknown>() => {
	const editableContext = useContext(EditableContext)

	if (!editableContext) {
		throw new Error("useEditableContext has to be used within <EditableContext.Provider>")
	}

	return editableContext as FormInstance<Values>
}
