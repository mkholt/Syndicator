import React from "react"

export type HomeProps = {
	unread?: boolean
	starred?: boolean
}

const Items: React.FC<HomeProps> = ({ unread, starred }) => {
	return (
		<p>Hello, {unread ? "Unread" : ""} {starred ? "Starred" : ""}</p>
	)
}

export default Items