export default {
	extends: ["stylelint-config-standard"],
	rules: {
		"selector-class-pattern": "^(?:[a-z][a-zA-Z0-9]*|ant-[a-z-]+)$",
		"keyframes-name-pattern": "^[a-z][a-zA-Z0-9]*$",
		"selector-pseudo-class-no-unknown": [true, { ignorePseudoClasses: ["global"] }],
		"color-no-hex": true,
		"color-named": "never",
		"declaration-property-value-disallowed-list": { "/.*/": ["/\\d(?:px|r?em|ch|d?v[hw]|ms)\\b/"] }
	},
	overrides: [
		{
			files: ["src/base.module.css"],
			rules: { "color-no-hex": null, "color-named": null, "declaration-property-value-disallowed-list": null }
		}
	]
}
