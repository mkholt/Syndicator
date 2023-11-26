import React from "react"
import { SignInButton } from "components"

const outerStyle: React.CSSProperties = {
	position: "absolute",
	height: "100%",
	width: "100%",
	display: "flex",
	justifyContent: "center"
}

const innerStyle: React.CSSProperties = {
	display: "flex",
	flexDirection: "row",
	justifyContent: "center",
	alignItems: "center"
}

export const SignInPage = () => {
	return (
		<div style={outerStyle}>
			<div style={innerStyle}>
				<div>
					<h1 style={{ textAlign: "center", "marginTop": 0 }}>Syndicator</h1>
					<div style={{ textAlign: "center" }}>
						<SignInButton />
					</div>
				</div>
			</div>
		</div>
	)
}