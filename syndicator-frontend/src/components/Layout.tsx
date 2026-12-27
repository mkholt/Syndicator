import { RemoteImages } from "./RemoteImages"
import { shell, sidebar, heading, footer, footerButton, subscriptions } from "./Layout.module.css"
import { useReaderEvents } from "hooks/useReaderEvents"
import logo from "assets/logo.svg"
import React from "react"
import { Outlet, useLocation } from "react-router-dom"
import { useHotkeys } from "react-hotkeys-hook"
import { KeyboardShortcuts } from "./KeyboardShortcuts"
import { AccountSettings } from "./AccountSettings"
import { MobileDrawer } from "./MobileDrawer"
import { Navigation } from "components"
import {
	Button,
	ConfigProvider,
	Divider,
	Grid,
	Layout as AntLayout,
	Modal,
	Segmented,
	Tooltip,
	Typography,
	theme
} from "antd"
import { MenuFoldOutlined, MenuUnfoldOutlined, QuestionCircleOutlined, SettingOutlined } from "@ant-design/icons"
import useLocalStorageState from "use-local-storage-state"

export const Layout = () => {
	const notifications = useReaderEvents()
	const [mode, setMode] = useLocalStorageState("theme", { defaultValue: "system" })
	const [size, setSize] = useLocalStorageState("textSize", { defaultValue: 18 })
	const [density, setDensity] = useLocalStorageState("listDensity", { defaultValue: "comfortable" })
	const [open, setOpen] = React.useState(false)
	const [help, setHelp] = React.useState(false)
	const [settings, setSettings] = React.useState(false)
	const [collapsed, setCollapsed] = useLocalStorageState("sidebarCollapsed", { defaultValue: false })
	const location = useLocation()
	const wide = !!Grid.useBreakpoint().lg
	const shortcutsEnabled = !settings && !help && !(open && !wide)
	// Match the typed character, not the physical slash key, across keyboard layouts.
	useHotkeys("*", () => setHelp(true), {
		enabled: shortcutsEnabled,
		ignoreEventWhen: (e) => e.key !== "?" || e.repeat || e.ctrlKey || e.metaKey || e.altKey
	})
	const media = React.useMemo(() => matchMedia("(prefers-color-scheme: dark)"), [])
	const [dark, setDark] = React.useState(media.matches)
	React.useEffect(() => {
		const update = () => setDark(media.matches)
		media.addEventListener("change", update)
		return () => media.removeEventListener("change", update)
	}, [media])
	React.useEffect(() => setOpen(false), [location, wide])
	const night = mode === "dark" || (mode === "system" && dark)
	const compact = wide && collapsed
	const toggleLabel = compact ? "Expand sidebar" : "Collapse sidebar"
	const nav = (
		<div className={sidebar} data-collapsed={compact} data-testid="sidebar">
			<div className={heading}>
				<img data-testid="sidebar-logo" src={logo} alt={compact ? "Syndicator" : ""} />
				{!compact && <Typography.Title level={4}>Syndicator</Typography.Title>}
				{wide && (
					<Tooltip title={toggleLabel} placement="right">
						<Button
							type="text"
							aria-label={toggleLabel}
							aria-expanded={!collapsed}
							icon={compact ? <MenuUnfoldOutlined /> : <MenuFoldOutlined />}
							onClick={() => setCollapsed(!collapsed)}
						/>
					</Tooltip>
				)}
			</div>
			<nav aria-label="Subscriptions">
				<Navigation />
			</nav>
			<footer className={footer} data-testid="sidebar-footer">
				<Tooltip title={compact ? "Keyboard shortcuts (?)" : null} placement="right">
					<Button
						className={footerButton}
						block
						type="text"
						icon={<QuestionCircleOutlined />}
						aria-label="Keyboard shortcuts"
						onClick={() => setHelp(true)}
					>
						{!compact && "Keyboard shortcuts"}
					</Button>
				</Tooltip>
				<Tooltip title={compact ? "Settings" : null} placement="right">
					<Button
						className={footerButton}
						block
						type="text"
						icon={<SettingOutlined />}
						aria-label="Settings"
						onClick={() => setSettings(true)}
					>
						{!compact && "Settings"}
					</Button>
				</Tooltip>
			</footer>
		</div>
	)
	return (
		<ConfigProvider
			theme={{
				algorithm: night ? theme.darkAlgorithm : theme.defaultAlgorithm,
				token: { controlHeight: wide ? 34 : 44, lineWidthFocus: 3 }
			}}
		>
			{notifications}
			<AntLayout className={shell} hasSider={wide} data-wide={wide} data-night={night} data-size={size}>
				{wide ? (
					<AntLayout.Sider
						theme="light"
						width="var(--sidebar-width)"
						collapsible
						trigger={null}
						collapsed={collapsed}
						collapsedWidth="var(--sidebar-collapsed-width)"
					>
						{nav}
					</AntLayout.Sider>
				) : (
					<>
						<Button className={subscriptions} data-reader-chrome onClick={() => setOpen(true)}>
							Subscriptions
						</Button>
						<MobileDrawer open={open} setOpen={setOpen} disabled={settings || help}>
							{nav}
						</MobileDrawer>
					</>
				)}
				<Outlet context={{ shortcutsEnabled, wide }} />
			</AntLayout>
			<KeyboardShortcuts open={help} onClose={() => setHelp(false)} />
			<Modal
				destroyOnHidden
				title="Settings"
				width="var(--settings-width)"
				open={settings}
				onCancel={() => setSettings(false)}
				footer={
					<Button type="primary" onClick={() => setSettings(false)}>
						Done
					</Button>
				}
			>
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
					options={[16, 18, 21, 24].map((value) => ({ value, label: `${value} px` }))}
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
				<Divider />
				<Typography.Title level={5}>Account</Typography.Title>
				<AccountSettings />
			</Modal>
		</ConfigProvider>
	)
}
