import React from "react"
import { Switch } from "antd"
import useLocalStorageState from "use-local-storage-state"

export const UnreadToggle = () => {
	const [unreadOnly, setUnreadOnly] = useLocalStorageState("unreadonly", {
		defaultValue: false
	})

	return (
		<Switch
			checkedChildren="Unread items"
			unCheckedChildren="All items"
			checked={unreadOnly}
			onChange={(c) => setUnreadOnly(c)}
		/>
	)
}
