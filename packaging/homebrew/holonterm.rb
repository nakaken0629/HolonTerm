cask "holonterm" do
  version "@VERSION@"
  sha256 "@SHA256_MACOS@"

  url "https://github.com/nakaken0629/HolonTerm/releases/download/v#{version}/HolonTerm-#{version}-macos.zip"
  name "HolonTerm"
  desc "Cyberpunk terminal whose ssh sessions float in cyberspace"
  homepage "https://github.com/nakaken0629/HolonTerm"

  depends_on macos: :monterey

  app "HolonTerm.app"

  zap trash: [
    "~/.config/holonterm",
    "~/Library/Application Support/Kenji Nakagaki/HolonTerm",
    "~/Library/Preferences/com.holonterm.HolonTerm.plist",
  ]
end
