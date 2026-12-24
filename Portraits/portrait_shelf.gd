extends RefCounted
## Loads paint files in the background and keeps them on hand, so the head's own load of
## them costs nothing. Kept in GDScript on purpose: C# releases its hold on a resource
## whenever its garbage collector runs, which can collide with fetching the same file again.

const Head = preload("res://Portraits/portrait_head.gd")
## Hair and clothes on hand, about 2.5 MB each. Every face stays.
const WARDROBE := 20

var _faces := Head.face_files()
var _paint: Dictionary[String, Resource] = {}
var _wardrobe: Array[String] = []
var _loading: Array[String] = []


func fetch_faces() -> void:
	fetch(_faces)


func fetch(files: PackedStringArray) -> void:
	for file in files:
		if file in _wardrobe:
			_wardrobe.erase(file)
			_wardrobe.append(file)
		if file not in _paint and file not in _loading:
			ResourceLoader.load_threaded_request(file)
			_loading.append(file)


## Shelves whatever has arrived, then says whether these files are all in. One that
## failed counts as in: the head will try it again and report it.
func ready(files: PackedStringArray) -> bool:
	for file: String in _loading.duplicate():
		var status := ResourceLoader.load_threaded_get_status(file)
		if status == ResourceLoader.THREAD_LOAD_IN_PROGRESS:
			continue
		_loading.erase(file)
		if status != ResourceLoader.THREAD_LOAD_LOADED:
			continue
		_paint[file] = ResourceLoader.load_threaded_get(file)
		if file in _faces:
			continue
		_wardrobe.append(file)
		if _wardrobe.size() > WARDROBE:
			_paint.erase(_wardrobe.pop_front())
	for file in files:
		if file in _loading:
			return false
	return true
