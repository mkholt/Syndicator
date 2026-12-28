import { readFileSync } from "node:fs"
import { defineConfig, loadEnv } from "vite"
import { theme } from "antd"
import react from "@vitejs/plugin-react"

// Ant injects its variables into the app document only. Emit the reader subset
// for both modes in the standalone stylesheet, using the same theme algorithms.
function articleTokens(night: boolean) {
	const token = theme.getDesignToken({ algorithm: night ? theme.darkAlgorithm : theme.defaultAlgorithm })
	return `:root[data-night="${night}"] {
		--ant-font-family: ${token.fontFamily};
		--ant-color-text: ${token.colorText};
		--ant-color-bg-container: ${token.colorBgContainer};
		--ant-color-link: ${token.colorLink};
		--ant-color-primary: ${token.colorPrimary};
		--ant-line-width-focus: ${token.lineWidthFocus}px;
		--ant-motion-duration-mid: ${token.motionDurationMid};
	}`
}

export default defineConfig(({ mode }) => {
	const env = loadEnv(mode, process.cwd(), "SSL_")
	return {
		plugins: [
			react(),
			{
				name: "article-theme",
				enforce: "pre",
				transform(css, id) {
					if (id.split("?")[0].endsWith("/article.css") && !id.includes("?url")) {
						return `${css}\n${articleTokens(false)}\n${articleTokens(true)}`
					}
				}
			}
		],
		test: { css: true },
		build: {
			rolldownOptions: {
				input: ["index.html", "microsoft.html"],
				output: {
					codeSplitting: {
						groups: [
							{ name: "react", tags: ["$initial"], test: /node_modules\/(react|react-dom|scheduler|react-router)\// },
							{ name: "ui-core", tags: ["$initial"], test: /node_modules\/(@rc-component|@ant-design)\// }
						]
					}
				}
			}
		},
		resolve: { tsconfigPaths: true },
		server: {
			port: 3000,
			strictPort: true,
			proxy: { "/api": { target: "https://localhost:5001", secure: false } },
			https:
				env.SSL_CRT_FILE && env.SSL_KEY_FILE
					? {
							cert: readFileSync(env.SSL_CRT_FILE),
							key: readFileSync(env.SSL_KEY_FILE)
						}
					: undefined
		}
	}
})
