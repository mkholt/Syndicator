import { useState, useEffect } from "react"
import { useToken } from "hooks"
import { apiRaw } from "lib"
import { useQuery } from "@tanstack/react-query"

export const useImage = (src: string) => {	
	const [ imageUrl, setImageUrl ] = useState<string>()

	const [ token ] = useToken()

	const { data: imageData, error } = useQuery({
		queryKey: ["image", src ?? "blank"],
		queryFn: async () => {
			const response = await apiRaw({ path: src, token: token ?? "" })
			return (response.ok) ? await response.blob() : undefined
		},
		staleTime: 300000,
		enabled: !!token && !!src
	})

	if (error) {
		console.error(error)
	}

	useEffect(() => {
		if (!imageData) {
			setImageUrl(undefined)
		}
		else {
			setImageUrl(URL.createObjectURL(imageData))
		}

		return () => {
			if (!imageUrl) return

			URL.revokeObjectURL(imageUrl)
		}
	}, [imageData])

	return imageUrl
}