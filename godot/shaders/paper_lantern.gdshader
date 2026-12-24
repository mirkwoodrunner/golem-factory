// One of the finale's paper lanterns (docs/finale-design.md §1): the picture in the middle of the quad, and the light
// round it. One MultiMesh for them all. Its light is added to what's behind it and its paper covers, in one blend.
//
// Unshaded: it burns the same whatever the hour. LanternLayer places it, in real seconds, as the finale runs.
shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform sampler2D picture : source_color, filter_linear_mipmap;
uniform vec2 picture_px = vec2(40.0, 48.0);
uniform float glow_px = 88.0;
uniform vec4 glow : source_color = vec4(0.941, 0.627, 0.251, 1.0); // fire #f0a040

varying flat float light;
varying vec2 local_px;

void vertex() {
	local_px = VERTEX;
	light = INSTANCE_CUSTOM.r; // how brightly it burns, 0 to 1
}

void fragment() {
	vec2 p = floor(local_px) + 0.5; // the light in steps; the picture as fine as it is drawn
	// Steps, as the lamps' pools have, and nothing at the edge.
	float near = ceil((1.0 - min(length(p) / glow_px, 1.0)) * 8.0) / 8.0;
	vec4 c = vec4(glow.rgb * near * near * 0.42, 0.0);
	vec2 uv = local_px / picture_px + 0.5;
	if (uv.x > 0.0 && uv.x < 1.0 && uv.y > 0.0 && uv.y < 1.0) {
		vec4 paper = texture(picture, uv);
		c = mix(c, vec4(paper.rgb, 1.0), paper.a);
	}
	COLOR = c * light * COLOR;
}
