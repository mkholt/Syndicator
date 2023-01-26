import React from "react"
import { LoaderFunctionArgs, useLoaderData } from "react-router-dom"

export const TagItemLoader = ({ params }: LoaderFunctionArgs) => {
	return [params.tagId ?? ""]
}

const TagItems: React.FC = () => {
	const data = useLoaderData() as string[]

	return <>Hello, {JSON.stringify(data)}</>
}

export default TagItems