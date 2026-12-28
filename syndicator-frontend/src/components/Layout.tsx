import { Settings, useAppearance } from "./Settings"
import {
	shell,
	sidebar,
	heading,
	footer,
	footerButton,
	subscriptions,
	mobileSider,
	backdrop,
	sidebarLogo
} from "./Layout.module.css"
import { useReaderEvents } from "hooks/useReaderEvents"
import logo from "assets/logo.svg"
import React from "react"
import { Outlet, useLocation, useMatches, useNavigate } from "react-router-dom"
import { useHotkeys } from "react-hotkeys-hook"
import { KeyboardShortcuts } from "./KeyboardShortcuts"
import { Navigation } from "components"
import { Button, ConfigProvider, Grid, Layout as AntLayout, Modal, Tooltip, Typography, theme } from "antd"
import {
	MenuOutlined,
	MenuFoldOutlined,
	MenuUnfoldOutlined,
	QuestionCircleOutlined,
	SettingOutlined
} from "@ant-design/icons"
import useLocalStorageState from "use-local-storage-state"

export const Layout = () => {
	const notifications = useReaderEvents()
	const { mode, size } = useAppearance()
	const navigate = useNavigate()
	const [open, setOpen] = React.useState(false)
	const [help, setHelp] = React.useState(false)
	const [settings, setSettings] = React.useState(false)
	const [collapsed, setCollapsed] = useLocalStorageState("sidebarCollapsed", { defaultValue: false })
	const location = useLocation()
	const wide = !!Grid.useBreakpoint().lg
	const mobileOpen = !wide && open
	const menuButton = React.useRef<HTMLButtonElement>(null)
	const closeButton = React.useRef<HTMLButtonElement>(null)
	const shortcutsEnabled = !settings && !help && !mobileOpen
	React.useEffect(() => {
		if (!mobileOpen) return
		closeButton.current?.focus()
		const trigger = menuButton.current
		return () => trigger?.focus()
	}, [mobileOpen])
	useHotkeys("escape", () => setOpen(false), { enabled: mobileOpen && !settings && !help })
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
	const inlineMenu = useMatches().some(({ handle, params }) => handle === "inlineMenu" && !params.itemId)
	const menu = !wide && (
		<Button
			ref={menuButton}
			className={subscriptions}
			data-reader-chrome
			type="text"
			icon={<MenuOutlined />}
			aria-label="Subscriptions"
			aria-expanded={open}
			onClick={() => setOpen(true)}
		/>
	)
	const nav = (
		<div className={sidebar} data-collapsed={compact} data-testid="sidebar">
			<div className={heading}>
				<img className={sidebarLogo} data-testid="sidebar-logo" src={logo} alt={compact ? "Syndicator" : ""} />
				{!compact && <Typography.Title level={4}>Syndicator</Typography.Title>}
				{wide ? (
					<Tooltip title={toggleLabel} placement="right">
						<Button
							type="text"
							aria-label={toggleLabel}
							aria-expanded={!collapsed}
							icon={compact ? <MenuUnfoldOutlined /> : <MenuFoldOutlined />}
							onClick={() => setCollapsed(!collapsed)}
						/>
					</Tooltip>
				) : (
					<Button
						ref={closeButton}
						type="text"
						aria-label="Close subscriptions"
						icon={<MenuFoldOutlined />}
						onClick={() => setOpen(false)}
					/>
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
						onClick={() => {
							if (location.pathname === "/settings") setOpen(false)
							else if (wide) setSettings(true)
							else navigate("/settings", { state: { fromSidebar: true } })
						}}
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
			<AntLayout className={shell} hasSider data-wide={wide} data-night={night} data-size={size}>
				{mobileOpen && <div className={backdrop} onClick={() => setOpen(false)} />}
				<AntLayout.Sider
					className={wide ? undefined : mobileSider}
					theme="light"
					width={wide ? "var(--sidebar-width)" : "var(--drawer-width)"}
					collapsible
					trigger={null}
					collapsed={wide ? collapsed : !open}
					collapsedWidth={wide ? "var(--sidebar-collapsed-width)" : 0}
				>
					{(wide || open) && nav}
				</AntLayout.Sider>
				<AntLayout inert={mobileOpen}>
					{!inlineMenu && menu}
					<Outlet context={{ shortcutsEnabled, wide, headerMenu: inlineMenu && menu ? menu : null }} />
				</AntLayout>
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
				<Settings />
			</Modal>
		</ConfigProvider>
	)
}
