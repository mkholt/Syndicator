import React from "react"
import { Flex, Select, Typography } from "antd"
import useLocalStorageState from "use-local-storage-state"
import { SessionContext } from "lib/auth"
import { useFeeds } from "hooks"

export function useRemoteImages() {
	const { userId } = React.useContext(SessionContext)
	const key = `syndicator:images:${userId}`
	const [mode, setMode] = useLocalStorageState(key, { defaultValue: "ask" })
	const [trusted, setTrusted] = useLocalStorageState<number[]>(`${key}:trusted`, { defaultValue: [] })
	const canTrust = mode === "ask" || mode === "trusted"
	function setFeedTrusted(feedId: number, enabled: boolean) {
		setTrusted((ids) => {
			if (ids.includes(feedId) === enabled) return ids
			return enabled ? [...ids, feedId] : ids.filter((id) => id !== feedId)
		})
	}
	return { mode, setMode, trusted, setTrusted, canTrust, setFeedTrusted }
}

export function RemoteImages() {
	const { mode, setMode, trusted, setTrusted, canTrust } = useRemoteImages()
	const { data: feeds } = useFeeds()
	const options = feeds?.map((feed) => ({ value: feed.id, label: feed.name })) ?? []
	return (
		<Flex vertical gap="small">
			<Typography.Title level={5}>Remote images</Typography.Title>
			<Typography.Paragraph>
				Loading images, artwork and posters can tell publishers when you read. This setting applies to this account in
				this browser.
			</Typography.Paragraph>
			<Select
				aria-label="Remote images"
				value={mode}
				onChange={setMode}
				options={[
					{ value: "ask", label: "Ask before loading" },
					{ value: "trusted", label: "Only for trusted feeds" },
					{ value: "never", label: "Never" },
					{ value: "always", label: "Always" }
				]}
			/>
			{canTrust && (
				<>
					<Typography.Text>Always load images from trusted feeds</Typography.Text>
					<Select
						mode="multiple"
						aria-label="Trusted feeds"
						placeholder="Choose trusted feeds"
						options={options}
						value={trusted.filter((id) => options.some((o) => o.value === id))}
						onChange={setTrusted}
					/>
				</>
			)}
		</Flex>
	)
}
