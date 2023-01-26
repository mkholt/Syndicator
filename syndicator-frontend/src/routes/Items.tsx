import React from "react"

export type HomeProps = {
	unread?: boolean
	starred?: boolean
}

export const Items: React.FC<HomeProps> = ({ unread, starred }) => {
	return (
		<p>Hello, {unread ? "Unread" : ""} {starred ? "Starred" : ""}</p>
	)
}
