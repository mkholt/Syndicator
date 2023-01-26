import React from "react"
import { useLoaderData } from "react-router-dom"

export const TagItems: React.FC = () => {
	const data = useLoaderData() as string[]

	return <>Hello, {JSON.stringify(data)}</>
}