fn main(){
 let args:Vec<_>=std::env::args_os().collect();
 celestix_cache::convert(std::path::Path::new(&args[1]),std::path::Path::new(&args[2])).unwrap();
}
