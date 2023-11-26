import React from "react"
import { useOutletContext } from "react-router-dom"

export type HeaderContext = {
	header: React.ReactNode
	setHeader: (header: React.ReactNode) => void
}

export const useHeader = (header: React.ReactNode) => {
	const { setHeader } = useOutletContext<HeaderContext>()

	React.useEffect(() => setHeader(header), [setHeader, header])
}
