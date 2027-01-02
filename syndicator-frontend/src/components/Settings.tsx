import { InstallButton } from "./InstallButton"
import React from "react"
import { Divider, Segmented, Typography } from "antd"
import useLocalStorageState from "use-local-storage-state"
import { sizePreview } from "../base.module.css"
import { AccountSettings } from "./AccountSettings"
import { RemoteImages } from "./RemoteImages"

export function useAppearance() {
	const [mode, setMode] = useLocalStorageState("theme", { defaultValue: "system" })
	const [size, setSize] = useLocalStorageState("textSize", { defaultValue: 18 })
	return { mode, setMode, size, setSize }
}

export function Settings() {
	const { mode, setMode, size, setSize } = useAppearance()
	const [density, setDensity] = useLocalStorageState("listDensity", { defaultValue: "comfortable" })
	return (
		<div>
			<Typography.Title level={5}>Theme</Typography.Title>
			<Segmented
				block
				aria-label="Theme"
				value={mode}
				onChange={setMode}
				options={[
					{ label: "Use device", value: "system" },
					{ label: "Light", value: "light" },
					{ label: "Dark", value: "dark" }
				]}
			/>
			<Typography.Title level={5}>Article text size</Typography.Title>
			<Segmented
				block
				aria-label="Article text size"
				value={size}
				onChange={setSize}
				options={[16, 18, 21, 24].map((value) => ({
					value,
					label: (
						<span className={sizePreview} data-size={value}>
							{value} px
						</span>
					)
				}))}
			/>
			<Typography.Title level={5}>Article list density</Typography.Title>
			<Segmented
				block
				aria-label="Article list density"
				value={density}
				onChange={setDensity}
				options={[
					{ label: "Comfortable", value: "comfortable" },
					{ label: "Compact", value: "compact" }
				]}
			/>
			<RemoteImages />
			<InstallButton />
			<Divider />
			<Typography.Title level={5}>Account</Typography.Title>
			<AccountSettings />
		</div>
	)
}
