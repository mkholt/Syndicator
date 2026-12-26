import tseslint from "typescript-eslint"

const inlineStyle = /^(style|styles|rootStyle|bodyStyle|maskStyle|drawerStyle|contentWrapperStyle|overlayStyle)$/i
const message = "Use a named CSS module class instead of inline styles."

export default [
	...tseslint.configs.recommended,
	{ files: ["browser/**/*.cjs"], rules: { "@typescript-eslint/no-require-imports": "off" } },
	{
		files: ["src/**/*.{js,jsx,ts,tsx}", "tests/**/*.{js,jsx,ts,tsx}", "public/**/*.js", "browser/**/*.cjs"],
		rules: {
			"no-restricted-syntax": [
				"error",
				{ selector: `JSXAttribute[name.name=${inlineStyle}]`, message },
				{ selector: "JSXOpeningElement[name.name=/^style$/i]", message },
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
