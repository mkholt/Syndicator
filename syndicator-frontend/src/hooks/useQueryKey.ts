import React from "react"
import { useLocation } from "react-router-dom"

export const useQueryKey = () => {
	const location = useLocation()
	const queryKey = React.useMemo(() => {
		const parts = location.pathname.split("/")
		const match = parts[1]

		if (match == "unread" || match == "starred") {
			return ["items", match]
		}

		return [match]
	}, [location.pathname])

	return queryKey
}
