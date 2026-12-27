import { readFileSync } from "node:fs"
import { defineConfig, loadEnv } from "vite"
import react from "@vitejs/plugin-react"

export default defineConfig(({ mode }) => {
	const env = loadEnv(mode, process.cwd(), "SSL_")
	return {
		plugins: [react()],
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
