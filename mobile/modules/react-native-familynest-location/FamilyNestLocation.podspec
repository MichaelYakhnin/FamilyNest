require "json"

package = JSON.parse(File.read(File.join(__dir__, "package.json")))

Pod::Spec.new do |s|
  s.name         = "FamilyNestLocation"
  s.version      = package["version"]
  s.summary      = package["description"]
  s.homepage     = "https://localhost/familynest"
  s.license      = package["license"]
  s.authors      = "FamilyNest"
  s.platforms    = { :ios => min_ios_version_supported }
  s.source       = { :path => "." }
  s.source_files = "ios/**/*.{h,m,mm}"
  s.frameworks   = "CoreLocation"

  install_modules_dependencies(s)
end
