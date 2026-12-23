shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, shadows_disabled, blend_mix;

const float BRIGHTNESS_MULTIPLIER = 2.2;

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_nearest;
uniform float outline_width = 0.008;

void fragment() {

	float d = min(min(UV.x, UV.y), UV2.x);
	float aa = max(fwidth(d), 0.00001);
	float body_mask = smoothstep(outline_width - aa, outline_width, d);

	vec3 behind = textureLod(screen_texture, SCREEN_UV, 0.0).rgb;
	vec3 body = behind * BRIGHTNESS_MULTIPLIER;

	ALBEDO = mix(vec3(1.0), body, body_mask);
	ALPHA = 1.0;
}