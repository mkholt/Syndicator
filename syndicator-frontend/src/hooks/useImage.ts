import { useState, useEffect } from "react"
import { useApi } from "lib"
import { useQuery } from "@tanstack/react-query"

export function useImage(src: string) {
	const [url, setUrl] = useState<string>()
	const api = useApi()
	const { data } = useQuery({
		queryKey: ["image", src],
		queryFn: ({ signal }) => api<Blob>({ path: src, blob: true, signal }),
		staleTime: 300000,
		enabled: !!src
	})
	useEffect(() => {
		const objectUrl = data && URL.createObjectURL(data)
		setUrl(objectUrl)
		return () => {
			if (objectUrl) URL.revokeObjectURL(objectUrl)
		}
	}, [data])
	return url
}
