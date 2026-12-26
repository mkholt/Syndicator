import { readFileSync } from "node:fs"
import { defineConfig, loadEnv } from "vite"
import react from "@vitejs/plugin-react"

export default defineConfig(({ mode }) => {
	const env = loadEnv(mode, process.cwd(), "SSL_")
	return {
		plugins: [react()],
		resolve: { tsconfigPaths: true },
		build: { rolldownOptions: { input: ["index.html", "redirect.html"] } },
		css: { modules: { localsConvention: "camelCaseOnly" } },
		server: {
			port: 3000,
			strictPort: true,
			proxy: { "/api": { target: "https://localhost:5001", secure: false } },
			https: env.SSL_CRT_FILE && env.SSL_KEY_FILE ? {
				cert: readFileSync(env.SSL_CRT_FILE),
				key: readFileSync(env.SSL_KEY_FILE)
			} : undefined
		}
	}
})
