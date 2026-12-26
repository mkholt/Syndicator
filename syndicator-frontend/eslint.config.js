import tseslint from "typescript-eslint"

const inlineStyle = /^(style|rootStyle|bodyStyle|maskStyle|drawerStyle|contentWrapperStyle|overlayStyle)$/i
const message = "Use named CSS module classes or Ant classNames slots instead of inline styles."

export default [
	...tseslint.configs.recommended,
	{ linterOptions: { reportUnusedDisableDirectives: "error" } },
	{ files: ["browser/**/*.cjs"], rules: { "@typescript-eslint/no-require-imports": "off" } },
	{
		files: ["src/**/*.{js,jsx,ts,tsx}", "tests/**/*.{js,jsx,ts,tsx}", "public/**/*.js", "browser/**/*.cjs"],
		rules: {
			"no-restricted-syntax": [
				"error",
				{ selector: `JSXAttribute[name.name=${inlineStyle}]`, message },
				// Ant semantic styles may depend on runtime props or theme tokens. Keep static slot maps in CSS.
				{
					selector:
						'JSXAttribute[name.name="styles"]:not([value.expression.type="ArrowFunctionExpression"]):not([value.expression.type="FunctionExpression"])',
					message
				},
				{
					selector: `ObjectExpression > Property[key.name="styles"], ObjectExpression > Property[key.value="styles"]`,
					message
				},
				{ selector: "JSXOpeningElement[name.name=/^style$/i]", message },
				{
					selector: String.raw`CallExpression[callee.property.name=/^(locator|querySelector|querySelectorAll|matches|closest)$/] > Literal[value=/\.ant(icon)?-/]`,
					message: "Use accessible roles, labels or app-owned selectors, not Ant implementation classes."
				},
				// Also cover component options and object spreads, including quoted keys.
				{
					selector: `ObjectExpression > Property[key.name=${inlineStyle}], ObjectExpression > Property[key.value=${inlineStyle}]`,
					message
				},
				{ selector: 'MemberExpression[property.name="style"], MemberExpression[property.value="style"]', message },
				{
					selector:
						"CallExpression[callee.property.name=/^(setAttribute|createElement)$/][arguments.0.value=/^style$/i]",
					message
				},
				{
					selector:
						"ImportDeclaration[source.value=/\\.css$/] > :matches(ImportDefaultSpecifier, ImportNamespaceSpecifier)",
					message: "Use named CSS module imports."
				}
			]
		}
	}
]
