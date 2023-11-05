import { DependencyList, useState } from "react"
import { useApiRaw } from "hooks"
import { useEffect } from "react"

export const useImage = (src: string, deps: DependencyList) => {	
	const [ imageUrl, setImageUrl ] = useState<string>()
	const response = useApiRaw({ path: src }, deps)

	useEffect(() => {
		if (!response || !response.ok) {
			setImageUrl(undefined)
			return
		}

		(async () => {
			const blob = await response.blob()
			setImageUrl(URL.createObjectURL(blob))
		})()

		return () => {
			if (!imageUrl) return

			URL.revokeObjectURL(imageUrl)
		}
	}, [response])

	return imageUrl
}