// eslint-disable-next-line @typescript-eslint/no-var-requires, no-undef
const { createProxyMiddleware } = require("http-proxy-middleware")

const context = [
	"/api",
]

// eslint-disable-next-line no-undef
module.exports = function (app) {
	const appProxy = createProxyMiddleware(context, {
		target: "https://localhost:5001",
		secure: false
	})

	app.use(appProxy)
}
