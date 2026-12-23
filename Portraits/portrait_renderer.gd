extends SubViewport
## One reusable booth per preview or sequential batch. Requests in the same
## frame coalesce. The viewport texture is live, so copy it for a permanent icon.

signal portrait_ready(texture: Texture2D)

const Booth = preload("res://Portraits/portrait_booth.gd")
const DNA = preload("res://Portraits/portrait_dna.gd")
const FINISH = preload("res://Portraits/portrait_finish.gdshader")

var _booth := Booth.new()
var _paint := TextureRect.new()
var _finish := ShaderMaterial.new()
var _revision := 0


func _ready() -> void:
	add_child(_booth)
	size = Booth.PORTRAIT_SIZE
	transparent_bg = true
	render_target_update_mode = SubViewport.UPDATE_DISABLED
	add_child(_paint)
	_paint.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_paint.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR
	_paint.size = Vector2(size)
	_finish.shader = FINISH
	_paint.material = _finish
	_booth.portrait_ready.connect(_on_capture)


func request_character(identity: String, age := -1, hair := -1, outfit := -1, sex := -1) -> void:
	var genes := DNA.from_seed(identity)
	if age >= 0:
		genes[DNA.Gene.AGE] = clampi(age, DNA.MIN_AGE, DNA.MAX_AGE)
	if sex >= 0:
		genes[DNA.Gene.SEX] = sex
	request_portrait(genes, Booth.DEFAULT_ANGLE, identity, hair, outfit)


func request_portrait(genes: PackedInt32Array, angle: int, identity: String, hair: int, outfit: int) -> void:
	_revision += 1
	_booth.request_portrait(genes, angle, identity, hair, outfit)


func set_cache_limit(captures: int) -> void:
	_booth.cache_limit = captures


func set_finish(enabled: bool) -> void:
	_finish.set_shader_parameter("strength", 1.0 if enabled else 0.0)


func _on_capture(texture: ImageTexture) -> void:
	_paint.texture = texture
	var revision := _revision
	render_target_update_mode = SubViewport.UPDATE_ONCE
	await RenderingServer.frame_post_draw
	if revision == _revision:
		portrait_ready.emit(get_texture())
