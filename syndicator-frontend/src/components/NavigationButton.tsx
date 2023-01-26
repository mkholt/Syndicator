import ListItemButton from "@mui/material/ListItemButton"
import ListItemIcon from "@mui/material/ListItemIcon"
import ListItemText from "@mui/material/ListItemText"
import React from "react"
import { Link } from "react-router-dom"

export interface NavigationButtonProps {
	text: string
	to: string
	open: boolean
	icon: JSX.Element
}

const NavigationButton: React.FC<NavigationButtonProps> = ({ text, to, open, icon }) => {
	return (
		<ListItemButton
			component={Link}
			to={to}
			sx={{
				minHeight: 48,
				justifyContent: open ? "initial" : "center",
				px: 2.5
			}}
			title={text}
		>
			<ListItemIcon
				sx={{
					minWidth: 0,
					mr: open ? 3 : "auto",
					justifyContent: "center"
				}}
			>
				{icon}
			</ListItemIcon>
			<ListItemText primary={text} sx={{ opacity: open ? 1 : 0 }} />
		</ListItemButton>
	)
}

export default NavigationButton