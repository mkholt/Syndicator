import { defineConfig, loadEnv } from "vite"
import react from "@vitejs/plugin-react"
import viteTsconfigPaths from "vite-tsconfig-paths"
import browserslistToEsbuild from "browserslist-to-esbuild"
import { nodePolyfills } from "vite-plugin-node-polyfills"
import { patchCssModules } from "vite-css-modules"

export default defineConfig(({ mode }) => {
	const env = loadEnv(mode, process.cwd(), "")

	return {
		// depending on your application, base can also be "/"
		base: "",
		plugins: [
			react(),
			nodePolyfills(),
			viteTsconfigPaths(),
			patchCssModules({
				generateSourceTypes: true
			})
		],
		build: {
			target: browserslistToEsbuild([
				"last 1 chrome version",
				"last 1 firefox version",
				"last 1 safari version"
			])
		},
		css: {
			modules: {
				localsConvention: "camelCaseOnly"
			}
		},
		server: {
			// this ensures that the browser opens upon server start
			open: true,
			// this sets a default port to 3000  
			port: 3000,
			proxy: {
				"/api": {
					target: "https://localhost:5001",
					secure: false
				}
			},
			https: {
				cert: env.SSL_CRT_FILE,
				key: env.SSL_KEY_FILE
			}
		}
	}
})