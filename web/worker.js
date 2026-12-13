import { androidRelease } from './android222.js';
import androidCss from './android222.css';
import { legacyWorker } from './android-existing.js';
import home from './index.html';
import app from './app.js.txt';
import windowsCss from './windows.css';
import updateManifest from './windows-update.json.txt';

import updateDownloadsJson from './windows-update-downloads.json.txt';
const UPDATE_DOWNLOADS = JSON.parse(updateDownloadsJson);

const RELEASE_ROOT = 'https://github.com/hamidkiller-u/nexora-windows/releases/download/';


// Buffer small updates from bounded upstream ranges so old clients also recover.
const UPDATE_PACKAGES = {"Nexora-Windows-Update-0.9.10-to-0.9.18-x64.zip":{"size":3825921,"sha256":"cff330db79d1361b5a7aa63053a16b0d114152304b7f8a0e0da90096ffe4a5a3"},"Nexora-Windows-Update-0.9.10-to-0.9.18-x86.zip":{"size":3812149,"sha256":"ea0b01f659e1d170fdce774ef75c8ec4645eb15a1b85467217e5c90d97778cc0"},"Nexora-Windows-Update-0.9.11-to-0.9.18-x64.zip":{"size":3826144,"sha256":"553adbadf479a6d63b9a15c922847194ecdea5de71dc5f877f26343ff8751ca6"},"Nexora-Windows-Update-0.9.11-to-0.9.18-x86.zip":{"size":3812372,"sha256":"2d4a2fab365fb4d5463d98f6f227a90e35bd970549b21d1795dceca519958ff8"},"Nexora-Windows-Update-0.9.12-to-0.9.18-x64.zip":{"size":3826361,"sha256":"f93b6a77c5dcd814c5e89975bb0a226e0256f6de101bc30813e740d9528164cb"},"Nexora-Windows-Update-0.9.12-to-0.9.18-x86.zip":{"size":3812577,"sha256":"9fd58820523b43b823622f78ded8c0a81ee3e536ee2bb68da7ea1e184fc1a627"},"Nexora-Windows-Update-0.9.13-to-0.9.18-x64.zip":{"size":3819391,"sha256":"dba1b3284701c2a274ad9fa8dce43f51448b260c4bac1fa5f800b6db738a98c9"},"Nexora-Windows-Update-0.9.13-to-0.9.18-x86.zip":{"size":3805605,"sha256":"2818e03e080f2314efeac0f172e6211368580de642a26994a443fbc08d7a123a"},"Nexora-Windows-Update-0.9.15-to-0.9.18-x64.zip":{"size":3819570,"sha256":"bfb42dd5521cfba0e6b3560e1a975f4ef3c61916879ca5e4f954fbfeb71e019d"},"Nexora-Windows-Update-0.9.15-to-0.9.18-x86.zip":{"size":3805788,"sha256":"bfb00432134a9f1b29667f1fde0d51276d8ab25620971f9500568b8c416e958f"},"Nexora-Windows-Update-0.9.17-to-0.9.18-x64.zip":{"size":3819754,"sha256":"fda8738bef02ad0cdf10053106ce82bb1adda5d09714a3e4dc6e109d485b7714"},"Nexora-Windows-Update-0.9.17-to-0.9.18-x86.zip":{"size":3805973,"sha256":"51117fddcdda038bb14d1511052008104bd625ec2624b6452894020063b63059"},"Nexora-Windows-Update-0.9.4-to-0.9.18-x64.zip":{"size":3824612,"sha256":"8fb7767abce65674e5f5ec63268b61f93e0ab464984a8d83d822bb37369257ee"},"Nexora-Windows-Update-0.9.4-to-0.9.18-x86.zip":{"size":3810842,"sha256":"a284376b2811af0e38de605f5362f99ac8f3024c53cd4df744d3f73aab54c1ec"},"Nexora-Windows-Update-0.9.5-to-0.9.18-x64.zip":{"size":3824835,"sha256":"ac11510fd87f2c55d65a6d739ba1c9ff8aef33cea93c0a1f8c7e0b9d53f181d9"},"Nexora-Windows-Update-0.9.5-to-0.9.18-x86.zip":{"size":3811063,"sha256":"55ab2ca5adad337fbb7047144dea570c3a8c6633721bc51fb10d5129aa35d1c2"},"Nexora-Windows-Update-0.9.6-to-0.9.18-x64.zip":{"size":3825058,"sha256":"dfebbb17a9907d8b99a1d85ddac2fe94dc7c688a8d6ee364d100b48dbef8d125"},"Nexora-Windows-Update-0.9.6-to-0.9.18-x86.zip":{"size":3811283,"sha256":"fce4795b73213b65c4b129dae228d7c0c3b82a2b9d24d08562ad15f64b0ff61e"},"Nexora-Windows-Update-0.9.7-to-0.9.18-x64.zip":{"size":3825274,"sha256":"9d3be71c679246ad08e87444837e5078f352e04cd3d0a0f9cc1812f25c5abf38"},"Nexora-Windows-Update-0.9.7-to-0.9.18-x86.zip":{"size":3811496,"sha256":"ca0a65d57f31e40975d3db072207e2704f1fa1eac87107a83dea44d93f4d673c"},"Nexora-Windows-Update-0.9.8-to-0.9.18-x64.zip":{"size":3825487,"sha256":"e51a2cf89892af7cd590b6264ba373a4f68b9443f8141f0faa4058dc6827e08e"},"Nexora-Windows-Update-0.9.8-to-0.9.18-x86.zip":{"size":3811711,"sha256":"831e78f55728bc73f6dc99a14ee3ddea3a49a6bb50be6a1d578fd6d98ccbd236"},"Nexora-Windows-Update-0.9.9-to-0.9.18-x64.zip":{"size":3825705,"sha256":"df897226d103dd21f571c138026e4343460f34d5052a72f0f9503c564cde3fdd"},"Nexora-Windows-Update-0.9.9-to-0.9.18-x86.zip":{"size":3811927,"sha256":"69b2c52c08e4bd4431764529191261ff78c93b2a89df5ce98e3d816be85bc1d5"},"Nexora-Windows-Update-0.9.3-to-0.9.12-any.zip":{"size":1546018,"sha256":"6f500f60d7643df9d5f21dd636c42f95b7f9dd41a5315e7603a449a4ee5ef540"},"Nexora-Windows-Update-0.9.10-to-0.9.19-x64.zip":{"size":3712520,"sha256":"6678d7828b29456f0486d9aab715c62cde543229141e6be73a79e7d6644d2396"},"Nexora-Windows-Update-0.9.10-to-0.9.19-x86.zip":{"size":3712515,"sha256":"e0b69b77fb65f15b2668d085a8007d85633e52c572508a3cf5a15da06b5b6959"},"Nexora-Windows-Update-0.9.11-to-0.9.19-x64.zip":{"size":3712521,"sha256":"bc9ba1fc62bec85015e42abf079593f6202c411e4b22c2113d7f3b23be56d602"},"Nexora-Windows-Update-0.9.11-to-0.9.19-x86.zip":{"size":3712517,"sha256":"5a60a63b1146e043a9145c544b0381ed5068c7257b1fa3de16ebf86d3ee104b5"},"Nexora-Windows-Update-0.9.12-to-0.9.19-x64.zip":{"size":3712519,"sha256":"eda9a1415c4f944f744d43bdfeb2fcced23b2e00309304f3dda90580952191a3"},"Nexora-Windows-Update-0.9.12-to-0.9.19-x86.zip":{"size":3712515,"sha256":"8a3de4a551c152bcfdc142eb297bae01696ca8ae8091519817c3f454d92af388"},"Nexora-Windows-Update-0.9.13-to-0.9.19-x64.zip":{"size":3712517,"sha256":"d4ece68cec38f6e7f7c886e69709ec748f8ff03eff5bd10237f9f72deb5d8ce8"},"Nexora-Windows-Update-0.9.13-to-0.9.19-x86.zip":{"size":3712516,"sha256":"6de714affbdce1c6805e96946509e595ac935c872627a6459b8385e7b0346b98"},"Nexora-Windows-Update-0.9.15-to-0.9.19-x64.zip":{"size":3712520,"sha256":"34159f5ee548b18950b5a1e7a85513b60236b49bdd3935b749e75112d735ac30"},"Nexora-Windows-Update-0.9.15-to-0.9.19-x86.zip":{"size":3712516,"sha256":"4768110757cda80c563162a3167f5fd0b032af463b65eee1508af60fc7a8a2a2"},"Nexora-Windows-Update-0.9.17-to-0.9.19-x64.zip":{"size":3712521,"sha256":"6c681f940a593dd773a2165ca4c1a81278d8b580fefea1a0f9584b3f9b1af7d8"},"Nexora-Windows-Update-0.9.17-to-0.9.19-x86.zip":{"size":3712517,"sha256":"72cd19fdcb2475168d02b98d610bdad088a6a242dce701ddb321e79280f7e9a5"},"Nexora-Windows-Update-0.9.18-to-0.9.19-x64.zip":{"size":3712519,"sha256":"7e28c3f0c4f764ca54a732e84387fc9e9c53a9cc0f9cef583d2505f1e5393239"},"Nexora-Windows-Update-0.9.18-to-0.9.19-x86.zip":{"size":3712517,"sha256":"d3fb1ce3d0d3936bf5097b31184757fb02de2c66a42b69aa0ae3825807581c9f"},"Nexora-Windows-Update-0.9.4-to-0.9.19-x64.zip":{"size":3712519,"sha256":"dd68bcad571338d5490ee2801946e9a3fe5636161de666a41613071e96c9b64a"},"Nexora-Windows-Update-0.9.4-to-0.9.19-x86.zip":{"size":3712516,"sha256":"110e50c0f4ef6e9a296ec08c0b6bb7da5b6c0e7570020c76ba83d38ed407da1f"},"Nexora-Windows-Update-0.9.5-to-0.9.19-x64.zip":{"size":3712520,"sha256":"49882e75a1e2ab3c4773789aacb1fac18bd69ddea17cff2856376489e3337153"},"Nexora-Windows-Update-0.9.5-to-0.9.19-x86.zip":{"size":3712515,"sha256":"d79b79e1ae045a5390199387f25b3cb100e48627730a52e95c01b9c6466711a8"},"Nexora-Windows-Update-0.9.6-to-0.9.19-x64.zip":{"size":3712518,"sha256":"379c006c07b409860ac3913dc5fbdcf9b5535a32c44b5063af65663ab34d31d3"},"Nexora-Windows-Update-0.9.6-to-0.9.19-x86.zip":{"size":3712515,"sha256":"3e90a89507c4a355197431c6380c04c1f023800f1b0bf7d70a0b0366a7644598"},"Nexora-Windows-Update-0.9.7-to-0.9.19-x64.zip":{"size":3712518,"sha256":"64e2bf4c746c6f9756eb7621cb42d8f8d8699175b8e27216c00c89030cc3d822"},"Nexora-Windows-Update-0.9.7-to-0.9.19-x86.zip":{"size":3712513,"sha256":"5786b598dbab21a851ef13b92b8cc120a46c3ffefcfc6bc884316ab890b67654"},"Nexora-Windows-Update-0.9.8-to-0.9.19-x64.zip":{"size":3712520,"sha256":"d2fdf64df252138b5c50b211938c93aaccaa99a5c492629fa4a65e7fe45c7e1b"},"Nexora-Windows-Update-0.9.8-to-0.9.19-x86.zip":{"size":3712513,"sha256":"17e0b3f122ce14627697c5c379a148adeec37ebd69eb09534909202bbbac3ce3"},"Nexora-Windows-Update-0.9.9-to-0.9.19-x64.zip":{"size":3712517,"sha256":"439c52da7b36e5851aaa92219437e4cc9ca4c33a0a55eab5e6d1e94e199f7fce"},"Nexora-Windows-Update-0.9.9-to-0.9.19-x86.zip":{"size":3712513,"sha256":"90114e9f905ed370103b51f01c9d2549dcffdad49d0437b6733906df6445c993"},"Nexora-Windows-Update-0.9.10-to-0.9.20-x64.zip":{"size":3691338,"sha256":"df3b2c4ce6a58469e3a8a2a7dfcfe2680809daa61f70c1c3940f5dc9542448be"},"Nexora-Windows-Update-0.9.10-to-0.9.20-x86.zip":{"size":3691656,"sha256":"4f63fd24d9a9a5397feca6fe8698bcf56a854b5427ff2216d49fa99d3654960c"},"Nexora-Windows-Update-0.9.11-to-0.9.20-x64.zip":{"size":3691340,"sha256":"38d5905caa88b2257191b4c699c2b67964a0ca1deabb724770e237432760bcfd"},"Nexora-Windows-Update-0.9.11-to-0.9.20-x86.zip":{"size":3691659,"sha256":"9d34876842742004e2f210890540146ed2a901b80f2daa9c26224f7101a6bc65"},"Nexora-Windows-Update-0.9.12-to-0.9.20-x64.zip":{"size":3691338,"sha256":"b016542cb2f6262c45960e7668a42f3d448147d59f8a2be6aa7af58504e5875e"},"Nexora-Windows-Update-0.9.12-to-0.9.20-x86.zip":{"size":3691655,"sha256":"70618850118d0d298a8bd42d076f85b94737f65814a9c8b6cedb7d46e02b8fcd"},"Nexora-Windows-Update-0.9.13-to-0.9.20-x64.zip":{"size":3691338,"sha256":"ac4c19998b4db9bee5c8adfe0eb78705da748a3f353398b9b2c8920fb29a10d9"},"Nexora-Windows-Update-0.9.13-to-0.9.20-x86.zip":{"size":3691655,"sha256":"b81ff9dd4112fd5135a4b5b49b2d9383ab62153eb5040bfa565716b1a1c06daa"},"Nexora-Windows-Update-0.9.15-to-0.9.20-x64.zip":{"size":3691338,"sha256":"bebdb9509f7b117fdd811c1c2908d6efdbf2e97347d78909b738ea3dfc64710b"},"Nexora-Windows-Update-0.9.15-to-0.9.20-x86.zip":{"size":3691656,"sha256":"0d33710b132ea58dd7cc7f29a54ec8aa4dffa6839a7a01e2a3a70b4c65d28150"},"Nexora-Windows-Update-0.9.17-to-0.9.20-x64.zip":{"size":3691341,"sha256":"fb743dc2d93e4ef9be3faf0a1db9e00f808e55bb454f20c64df5a4cd0ec31c41"},"Nexora-Windows-Update-0.9.17-to-0.9.20-x86.zip":{"size":3691655,"sha256":"cd4d1d4493e3eb7bdd416fde815ebae4fe2dca8ffe7b4613dc3062c78fe46230"},"Nexora-Windows-Update-0.9.18-to-0.9.20-x64.zip":{"size":3691339,"sha256":"367f598eba3708a1d0a23aa141bbe70ff9d17af13a69b8193bfe5a12ae69f2d7"},"Nexora-Windows-Update-0.9.18-to-0.9.20-x86.zip":{"size":3691656,"sha256":"a0e36eedd0f4ac2bd3b01b0aec4cb4c823d7987e98eb03bc4eb3a8966867b74d"},"Nexora-Windows-Update-0.9.19-to-0.9.20-x64.zip":{"size":3691222,"sha256":"9199cedce9bba0a367b3f80dc13c33498658a20bed8e274e2e66674fce6893d5"},"Nexora-Windows-Update-0.9.19-to-0.9.20-x86.zip":{"size":3691539,"sha256":"40df619b651ed9356d35b99283951c0f69222ea2c92f815298b6fa0f5815c0fa"},"Nexora-Windows-Update-0.9.4-to-0.9.20-x64.zip":{"size":3691340,"sha256":"9a962f48563bcfd5ea113cf5b3401ae02fb9e79d35edfde7e25aa0a6aad38fe0"},"Nexora-Windows-Update-0.9.4-to-0.9.20-x86.zip":{"size":3691655,"sha256":"069f8b77f8b91fc376ba102a0e671760d816fbd65d9471d346ce6b0adf374cc3"},"Nexora-Windows-Update-0.9.5-to-0.9.20-x64.zip":{"size":3691338,"sha256":"7a1bda7a4146ef52149132cefc70603d413ed73b50b74930cd778b1cb6074cda"},"Nexora-Windows-Update-0.9.5-to-0.9.20-x86.zip":{"size":3691657,"sha256":"aaaa1615cd1616e02281e9cbb495bf6a0ebcfff9b45b29e3b2788407303873e6"},"Nexora-Windows-Update-0.9.6-to-0.9.20-x64.zip":{"size":3691338,"sha256":"4b49042acb9713d18495f1530eba945499dec388110cb0036e2a0c81ea9d4c6b"},"Nexora-Windows-Update-0.9.6-to-0.9.20-x86.zip":{"size":3691656,"sha256":"1990d5c3666e863e79c991498acb2ad04bc867dfb6936e4f3172afa21784df01"},"Nexora-Windows-Update-0.9.7-to-0.9.20-x64.zip":{"size":3691336,"sha256":"4570a3934b6a18669de67fea5220142cd1047e89658fa814d6aaa9ab19660b5a"},"Nexora-Windows-Update-0.9.7-to-0.9.20-x86.zip":{"size":3691654,"sha256":"cd8d6ccc16931477a348cbd598883cb1eb1348c48f7677383ff38155d2817b5d"},"Nexora-Windows-Update-0.9.8-to-0.9.20-x64.zip":{"size":3691337,"sha256":"f911e88da630850f731d179ebce0169e399d0edaec7063b9167cf283d96d869d"},"Nexora-Windows-Update-0.9.8-to-0.9.20-x86.zip":{"size":3691655,"sha256":"2fe2af9c08b03946a664136ccfd3d94a25088f13205e909bb49360bf6d519fb6"},"Nexora-Windows-Update-0.9.9-to-0.9.20-x64.zip":{"size":3691336,"sha256":"22c265008ecca9407ac7b0cdfc283f17bb0c740c1a397ac89530bf0bfeae458d"},"Nexora-Windows-Update-0.9.9-to-0.9.20-x86.zip":{"size":3691655,"sha256":"1b45cb5ec06ac0c85d000753385c644360353ad0d6271b181b95b990efaf7678"},"Nexora-Windows-Update-0.9.10-to-0.9.21-x64.zip":{"size":3692469,"sha256":"3994bb405106d0623c343c28c82c84201ff1b6b97e45c24bd2dbe0bbe42ce192"},"Nexora-Windows-Update-0.9.10-to-0.9.21-x86.zip":{"size":3692786,"sha256":"87844d8ff3d239d03b0b787b1bbad94bf08e149a14170fb369d7ee88eff8c83f"},"Nexora-Windows-Update-0.9.11-to-0.9.21-x64.zip":{"size":3692469,"sha256":"72675e8343ae722c9b901d0943ddb44fb5c438741125bfcd586465a4c3ea851e"},"Nexora-Windows-Update-0.9.11-to-0.9.21-x86.zip":{"size":3692786,"sha256":"4ae81c7de3a4176a1e3505645a94306cc8077e86f780e0d60e4316fa2dfcdc8d"},"Nexora-Windows-Update-0.9.12-to-0.9.21-x64.zip":{"size":3692467,"sha256":"afc52a0c102d4fc142a0713458a1500d8b89a4924ff06898b9e913b3d5337732"},"Nexora-Windows-Update-0.9.12-to-0.9.21-x86.zip":{"size":3692785,"sha256":"61c34931f983fa243d27961c3073c942dc27131841cdcdd5669ebee6eeea4e9f"},"Nexora-Windows-Update-0.9.13-to-0.9.21-x64.zip":{"size":3692468,"sha256":"81aa130cd15b1268d5d167946c76614dc943b7d020f51bd01812beb9e83a2e53"},"Nexora-Windows-Update-0.9.13-to-0.9.21-x86.zip":{"size":3692785,"sha256":"03123c96bdbbf04bb41621a9abd03ae72b523aab8211d5eb198e0b98fcf4181b"},"Nexora-Windows-Update-0.9.15-to-0.9.21-x64.zip":{"size":3692468,"sha256":"280d08284aa56186b28a51bc9cd342a3d9fdafbf8a3adff71d496df6aff71355"},"Nexora-Windows-Update-0.9.15-to-0.9.21-x86.zip":{"size":3692786,"sha256":"dd5ee8011285c120228936b774634c5805e5e363ef3729d47e67a6615c35167f"},"Nexora-Windows-Update-0.9.17-to-0.9.21-x64.zip":{"size":3692470,"sha256":"d48e15f34778cea18c6cedf761f527d90d98f65f5eabbfba5074ee6238ab85a2"},"Nexora-Windows-Update-0.9.17-to-0.9.21-x86.zip":{"size":3692786,"sha256":"1cff4ea8091dffaedbb60cae0834fbcd1914ec542a3af2f05d1a89b469631160"},"Nexora-Windows-Update-0.9.18-to-0.9.21-x64.zip":{"size":3692469,"sha256":"266ae2cb5ec724e2e7ac93630f2bfb990e051cb8048e5581dc126a29e61b29f2"},"Nexora-Windows-Update-0.9.18-to-0.9.21-x86.zip":{"size":3692784,"sha256":"5fff7879b8b0da1f36e4bfda3e78781f18292829a75229299c214935a05dbd63"},"Nexora-Windows-Update-0.9.19-to-0.9.21-x64.zip":{"size":3692352,"sha256":"200e4ad49ab098854d17e58806e95c1d83a59e0fcdf16047bc4237e885fd4be4"},"Nexora-Windows-Update-0.9.19-to-0.9.21-x86.zip":{"size":3692669,"sha256":"b0095fa8eefeb83308b4fa6e2ba7a900072aad78eea5bd9d708cc4f61540d23a"},"Nexora-Windows-Update-0.9.20-to-0.9.21-x64.zip":{"size":3692353,"sha256":"595b3bdbd134f57bde7b27c3b09e689e33d9c0a7949cef81db0d166cefb13aee"},"Nexora-Windows-Update-0.9.20-to-0.9.21-x86.zip":{"size":3692668,"sha256":"de2b420cf170db64c4bb0456e9a626e042f0d52f432ad6097ce9fb282f5b1b06"},"Nexora-Windows-Update-0.9.4-to-0.9.21-x64.zip":{"size":3692469,"sha256":"701ca49e0b92cd61eada206639e715da9c8c0348586e858d7bc2628913c01ffc"},"Nexora-Windows-Update-0.9.4-to-0.9.21-x86.zip":{"size":3692785,"sha256":"59439bbec1dbd614fed3c909890b540c4cd346f93b5a2a2c240f7c7394d8e96a"},"Nexora-Windows-Update-0.9.5-to-0.9.21-x64.zip":{"size":3692471,"sha256":"51e5c17abff7ed87776c719fd7d0b271a07a9e2ba2d59aeceb24f76a9438814e"},"Nexora-Windows-Update-0.9.5-to-0.9.21-x86.zip":{"size":3692786,"sha256":"436f95f1d88e6335b7134d3973eb5d87e3a6704c29e1bc2ecd114653055ee1a5"},"Nexora-Windows-Update-0.9.6-to-0.9.21-x64.zip":{"size":3692472,"sha256":"46ed997d9dd4dc7105f683cb836636ae74039025c22b156462fb1441488ccf34"},"Nexora-Windows-Update-0.9.6-to-0.9.21-x86.zip":{"size":3692786,"sha256":"63001a988d30272b70ec45ba3ece73d4970af875349089263d6d109b0dab1fa9"},"Nexora-Windows-Update-0.9.7-to-0.9.21-x64.zip":{"size":3692470,"sha256":"824a02e7559e458e1c5c9a51dd163fec6a55cea4fefacf51b6f2a5549bb29bac"},"Nexora-Windows-Update-0.9.7-to-0.9.21-x86.zip":{"size":3692785,"sha256":"424c894257f625f48f3977d25c0d5c395449a5b1df11652673120105f17c4d16"},"Nexora-Windows-Update-0.9.8-to-0.9.21-x64.zip":{"size":3692470,"sha256":"447d45cde0c284a8bdbb2d237daf80177f3c4c2280cbfc547306876ee45a72ce"},"Nexora-Windows-Update-0.9.8-to-0.9.21-x86.zip":{"size":3692784,"sha256":"c7e2e7997c6bf11bfbc3f8a3399a8e9672a215b1ea552ba83f586451e10b0c28"},"Nexora-Windows-Update-0.9.9-to-0.9.21-x64.zip":{"size":3692466,"sha256":"05a3fdc81ca0b47b2383b814a5c2286759db4f3f7ddb9b68b6778e7c2574da89"},"Nexora-Windows-Update-0.9.9-to-0.9.21-x86.zip":{"size":3692785,"sha256":"c1920098d36975c22434ee0b4a5fdebc37c68468629a2dbc801ca881657596b1"},"Nexora-Windows-Update-0.9.10-to-0.9.22-x64.zip":{"size":3693120,"sha256":"3e3e83a04314cab03b0d51571903c1715e0aff81976351fc170daf9437b748c3"},"Nexora-Windows-Update-0.9.10-to-0.9.22-x86.zip":{"size":3693430,"sha256":"987e3c1d823fe1f0bf677d6efc14ee17438de3c90f9d885b51aa854a7677dcc5"},"Nexora-Windows-Update-0.9.11-to-0.9.22-x64.zip":{"size":3693118,"sha256":"cc9f10bf08dc7ae8693b22aa0f19c8055579ce35101f108c462a7ab46683b02f"},"Nexora-Windows-Update-0.9.11-to-0.9.22-x86.zip":{"size":3693433,"sha256":"8f122fbbc57194419079f1f43f94fdbac8a28f08913672f76044d6ff5a186cef"},"Nexora-Windows-Update-0.9.12-to-0.9.22-x64.zip":{"size":3693119,"sha256":"1186856604250792e6b5e0034fcec2e6a8ddc1695cb53eeb8db1531ad9dd365f"},"Nexora-Windows-Update-0.9.12-to-0.9.22-x86.zip":{"size":3693431,"sha256":"82226070c03c6ed62cc28f871149d4d99dd4d61d11fa8e372a2afc49ae4363b9"},"Nexora-Windows-Update-0.9.13-to-0.9.22-x64.zip":{"size":3693117,"sha256":"afef0a2c3f173c3abdcd23e39a3c1a3ac733d0094bd767e414491f72199b9a59"},"Nexora-Windows-Update-0.9.13-to-0.9.22-x86.zip":{"size":3693431,"sha256":"0b6bd9f95a9581ac8ef05673d19d9d1a5cd9e0d319408450f95def5c2e839937"},"Nexora-Windows-Update-0.9.15-to-0.9.22-x64.zip":{"size":3693117,"sha256":"45ce1dea1481ef5fd79a8ad762f7d5608b8e1edc6d22e1295e6ec2089f872ce3"},"Nexora-Windows-Update-0.9.15-to-0.9.22-x86.zip":{"size":3693430,"sha256":"ce6f1578dc7148adb4e17b97d8ed9635a3729353054fba3e73ee34d79e1707a5"},"Nexora-Windows-Update-0.9.17-to-0.9.22-x64.zip":{"size":3693120,"sha256":"aef59eca83c3b155eb22084e4a49567ae59541f2db38bd69a42fefc80f84760f"},"Nexora-Windows-Update-0.9.17-to-0.9.22-x86.zip":{"size":3693432,"sha256":"f72aced7c76920a69d98d50780daaec2098a2eabd483d2ef800c61216b7dc9dc"},"Nexora-Windows-Update-0.9.18-to-0.9.22-x64.zip":{"size":3693118,"sha256":"e66ddc8cb48cf25129759d19b0bd22eb13d6db68d2674cd3a3226ce6092bbf7a"},"Nexora-Windows-Update-0.9.18-to-0.9.22-x86.zip":{"size":3693431,"sha256":"b630ea2196e1ae9e4c49d2ba5adfcec8688f08ccadfe91660abdfda921c13c95"},"Nexora-Windows-Update-0.9.19-to-0.9.22-x64.zip":{"size":3693002,"sha256":"c22c0a622eab68233df3f3f8d0bb72c4d2411613ef3fa6895df430ba9e6518cf"},"Nexora-Windows-Update-0.9.19-to-0.9.22-x86.zip":{"size":3693314,"sha256":"c95c293cc104e458dcff360d7e2f4ba69933bed2404896306d435f4ee9bb9972"},"Nexora-Windows-Update-0.9.20-to-0.9.22-x64.zip":{"size":3693000,"sha256":"994be0d11c8ff5b7a0335897b599610907e6c49c3803cc9deb981d1fed848f50"},"Nexora-Windows-Update-0.9.20-to-0.9.22-x86.zip":{"size":3693313,"sha256":"2d8aa5685232c47b312b0a8ef641a26ffbab7eac220c854ec207fbc328aad61a"},"Nexora-Windows-Update-0.9.21-to-0.9.22-x64.zip":{"size":3693002,"sha256":"a4f22a085982c83b9e93e75eab7c21042fe279e0f6d9a4c32576d6ad8b608fd6"},"Nexora-Windows-Update-0.9.21-to-0.9.22-x86.zip":{"size":3693315,"sha256":"8e23be1b213234d675883d786da4f94e5feff18424308b083f75bbae0261950c"},"Nexora-Windows-Update-0.9.4-to-0.9.22-x64.zip":{"size":3693117,"sha256":"0a70ff8fbcdc27b42c7b716e2d9dbf35ba8ae94ae98a472427b9a73bbb138950"},"Nexora-Windows-Update-0.9.4-to-0.9.22-x86.zip":{"size":3693432,"sha256":"c8e672cec0468f019a6a2141bcc324f8cfa0f1933a4e5501df120d603d13c982"},"Nexora-Windows-Update-0.9.5-to-0.9.22-x64.zip":{"size":3693119,"sha256":"fc7227cc658e9a7dd1d880c913b59448991a6d506e06c4e3e931daa44bff75ca"},"Nexora-Windows-Update-0.9.5-to-0.9.22-x86.zip":{"size":3693431,"sha256":"a4b89365e2b7f3c5582beccd5c31526326ebe0318a30fad23ad30107d06bdc1b"},"Nexora-Windows-Update-0.9.6-to-0.9.22-x64.zip":{"size":3693118,"sha256":"dcea43db4d289d973373c20d39890004351718dc4f03c625edd56be77c9af7f0"},"Nexora-Windows-Update-0.9.6-to-0.9.22-x86.zip":{"size":3693431,"sha256":"869e7bb1f194368c0b27e0ddedc74884f9800daf8b7a64c1a7a04fed123969f8"},"Nexora-Windows-Update-0.9.7-to-0.9.22-x64.zip":{"size":3693115,"sha256":"0486259b7448a7888042bd4cb4f2fc2e340bc39f13c41fb480ecbba985e2e95c"},"Nexora-Windows-Update-0.9.7-to-0.9.22-x86.zip":{"size":3693430,"sha256":"de1b7f2a7102566279d10850365942db38b26ad7e2d6f8165e741b92926a8fcb"},"Nexora-Windows-Update-0.9.8-to-0.9.22-x64.zip":{"size":3693116,"sha256":"b3262055c5e01fc188b02d9628333da6c6e703d1193c4c52b17396f7c525cf4d"},"Nexora-Windows-Update-0.9.8-to-0.9.22-x86.zip":{"size":3693430,"sha256":"1084f45bd91395942dddd0f0065b245fcdbd4dcbca662169d14d9444c1814154"},"Nexora-Windows-Update-0.9.9-to-0.9.22-x64.zip":{"size":3693113,"sha256":"955c816cfc54198043d6639f789f4cfb5f722f63037d528ab31fc8c615cf01f3"},"Nexora-Windows-Update-0.9.9-to-0.9.22-x86.zip":{"size":3693428,"sha256":"ad8d5c5e67a4390e52cee5c0801ba1eb813faf897329670f5872186a9ba11fb9"},"Nexora-Windows-Update-0.9.22-to-0.9.23-x64.zip":{"size":12631119,"sha256":"c699fb13a978b8f633bdb4f95649e7e6de3d56d0ca0726230db9debcb593a62e"},"Nexora-Windows-Update-0.9.22-to-0.9.23-x86.zip":{"size":12631118,"sha256":"a1c7c3040452977667c03eed3854621dba82f40cd0bc515fd7fc172ad6f3d216"},"Nexora-Windows-Update-0.9.23-to-0.9.24-x64.zip":{"size":3728027,"sha256":"67abfda97f812bcb599012094fb17eaa2f2af486c0bfbddb7153a0c623f79caa"},"Nexora-Windows-Update-0.9.23-to-0.9.24-x86.zip":{"size":3728030,"sha256":"8a3057f64916a791e64ead338ffb4156a7fe52c6116fb1f39789da9d2254c365"},"Nexora-Windows-Update-0.9.23-to-0.9.25-x64.zip":{"size":3843545,"sha256":"8c7eee4685cf62af97e60dd8e539d2fa4222aef51700feff6d5db4d6913ab93f"},"Nexora-Windows-Update-0.9.23-to-0.9.25-x86.zip":{"size":3829771,"sha256":"ef2b5cd097dfcefd27b0a883be81b9be09723306226f66621ce62e7c7e6f098c"},"Nexora-Windows-Update-0.9.24-to-0.9.25-x64.zip":{"size":3843690,"sha256":"839dd7c14f5fb0c89cd2380b2a7cfc0748cfc5edf022ccacc5431cc003dfac03"},"Nexora-Windows-Update-0.9.24-to-0.9.25-x86.zip":{"size":3829947,"sha256":"3e5cd6c0d73fd85211b51b3e9135a5b6c03fd2177ac03f3931be036a8daf73d1"}};
async function verifiedSmallUpdate(url, item) {
  const output = new Uint8Array(item.size);
  const chunkSize = 512 * 1024;
  const count = Math.ceil(item.size / chunkSize);
  for (let batch = 0; batch < count; batch += 4) {
    await Promise.all(Array.from({length: Math.min(4, count - batch)}, async (_, i) => {
      const start = (batch + i) * chunkSize;
      const end = Math.min(item.size - 1, start + chunkSize - 1);
      for (let attempt = 0; attempt < 2; attempt++) {
        try {
          const response = await fetch(url, {headers: {'Range': `bytes=${start}-${end}`}, redirect: 'follow', signal: AbortSignal.timeout(20000)});
          if (response.status !== 206 || response.headers.get('Content-Range') !== `bytes ${start}-${end}/${item.size}`) throw new Error('Update range mismatch');
          const body = new Uint8Array(await response.arrayBuffer());
          if (body.length !== end - start + 1) throw new Error('Incomplete update range');
          output.set(body, start);
          return;
        } catch (error) { if (attempt === 1) throw error; }
      }
    }));
  }
  const hash = Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', output)), b => b.toString(16).padStart(2, '0')).join('');
  if (hash !== item.sha256) throw new Error('Update digest mismatch');
  return output;
}

function protect(response) {
  const result = new Response(response.body, response);
  result.headers.set('X-Content-Type-Options', 'nosniff');
  result.headers.set('Referrer-Policy', 'strict-origin-when-cross-origin');
  result.headers.set('X-Frame-Options', 'DENY');
  return result;
}

function text(request, body, type, cache = 'no-cache') {
  return protect(new Response(request.method === 'HEAD' ? null : body, {
    headers: {'Content-Type': type + '; charset=utf-8', 'Cache-Control': cache}
  }));
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    const path = url.pathname;
    const androidResponse = await androidRelease(request, env);
    if (androidResponse) return androidResponse;
    if (path === "/android222.css") return text(request, androidCss, "text/css");
    if ((request.method === 'GET' || request.method === 'HEAD')) {
      if (path === '/' || path === '/index.html') return text(request, home, 'text/html');
      if (path === '/app.js') return text(request, app, 'text/javascript');
      if (path === '/windows.css') return text(request, windowsCss, 'text/css');
      if (path === '/windows-update.json') return text(request, updateManifest, 'application/json', 'no-cache, no-store, must-revalidate');
      const sourceMatch = /^\/downloads\/Nexora-Source-(\d+\.\d+\.\d+)\.zip$/.exec(path);
      if (sourceMatch) {
        const upstream = await fetch('https://codeload.github.com/hamidkiller-u/nexora-windows/zip/' + (sourceMatch[1] === '0.9.24' ? 'e2afd0dba59e9a9269ee566910c73b834f58f16d' : 'refs/tags/v' + sourceMatch[1]), {method: request.method, redirect: 'follow'});
        const result = protect(upstream);
        result.headers.set('Content-Type', 'application/zip');
        result.headers.set('Content-Disposition', 'attachment; filename="Nexora-Source-' + sourceMatch[1] + '.zip"');
        return result;
      }
      const match = /^\/downloads\/(Nexora-Setup-(\d+\.\d+\.\d+)-(?:x64|x86)\.exe|Nexora-Windows-Update-\d+\.\d+\.\d+-to-(\d+\.\d+\.\d+)-(?:x64|x86|any)\.zip)$/.exec(path);
      if (match) {
        const headers = new Headers();
        for (const name of ['Range', 'If-Range', 'If-None-Match']) {
          if (request.headers.has(name)) headers.set(name, request.headers.get(name));
        }
        const upstreamUrl = UPDATE_DOWNLOADS[match[1]] || RELEASE_ROOT + 'v' + (match[2] || match[3]) + '/' + match[1];
        const item = UPDATE_PACKAGES[match[1]];
        // Preserve old clients: do not relay binary bodies through a stalled site/proxy route.
        // Immutable upstream assets retain the exact published size, SHA-256 and Range support.
        if (item && match[1].endsWith('.zip') &&
            upstreamUrl.startsWith('https://raw.githubusercontent.com/hamidkiller-u/nexora-windows/')) {
          return protect(new Response(null, {status: 307, headers: {
            'Location': upstreamUrl, 'Cache-Control': 'no-store', 'Content-Length': '0'
          }}));
        }

        if (request.method === 'GET' && item && item.size <= 8 * 1024 * 1024 &&
            (!headers.has('Range') || headers.get('Range') === `bytes=0-${item.size - 1}`)) {
          try {
            const body = await verifiedSmallUpdate(upstreamUrl, item);
            const ranged = headers.has('Range');
            const result = protect(new Response(body, {status: ranged ? 206 : 200, headers: {
              'Content-Type': 'application/octet-stream', 'Content-Length': String(body.length),
              'Content-Disposition': 'attachment; filename="' + match[1] + '"',
              'Cache-Control': 'no-store', 'Accept-Ranges': 'bytes'
            }}));
            if (ranged) result.headers.set('Content-Range', `bytes 0-${item.size - 1}/${item.size}`);
            return result;
          } catch (_) { return protect(new Response('Update temporarily unavailable; please retry.', {status: 502, headers: {'Cache-Control': 'no-store'}})); }
        }
        const upstream = await fetch(upstreamUrl, {method: request.method, headers, redirect: 'follow'});
        const result = protect(upstream);
        result.headers.set('Content-Type', 'application/octet-stream');
        result.headers.set('Content-Disposition', 'attachment; filename="' + match[1] + '"');
        result.headers.set('Accept-Ranges', 'bytes');
        return result;
      }
      if (path === '/media/windows-teaser.mp4' || path === '/media/windows-poster.jpg') {
        const video = path.endsWith('.mp4');
        const filename = video ? 'windows-teaser.mp4' : 'windows-poster.jpg';
        const stored = await env.WINDOWS_MEDIA.getWithMetadata('nexora/windows/cinematic-snap-0924/' + filename, {type: 'arrayBuffer'});
        if (!stored.value) return protect(new Response('Media not found', {status: 404}));
        const data = stored.value;
        const size = data.byteLength;
        const etag = '"' + stored.metadata.sha256 + '"';
        const headers = new Headers({
          'Content-Type': video ? 'video/mp4' : 'image/jpeg',
          'Content-Disposition': 'inline', 'Accept-Ranges': 'bytes',
          'Cache-Control': 'public, max-age=3600', 'ETag': etag
        });
        if (request.headers.get('If-None-Match') === etag) return protect(new Response(null, {status: 304, headers}));
        const range = request.headers.get('Range');
        const ifRange = request.headers.get('If-Range');
        if (range && (!ifRange || ifRange === etag)) {
          const match = /^bytes=(\d*)-(\d*)$/.exec(range);
          let start = 0, end = size - 1;
          if (!match || (!match[1] && !match[2])) {
            headers.set('Content-Range', 'bytes */' + size);
            return protect(new Response(null, {status: 416, headers}));
          }
          if (match[1]) { start = Number(match[1]); if (match[2]) end = Math.min(end, Number(match[2])); }
          else { start = Math.max(0, size - Number(match[2])); }
          if (start > end || start >= size || !Number.isSafeInteger(start) || !Number.isSafeInteger(end)) {
            headers.set('Content-Range', 'bytes */' + size);
            return protect(new Response(null, {status: 416, headers}));
          }
          headers.set('Content-Range', `bytes ${start}-${end}/${size}`);
          headers.set('Content-Length', String(end - start + 1));
          return protect(new Response(request.method === 'HEAD' ? null : data.slice(start, end + 1), {status: 206, headers}));
        }
        headers.set('Content-Length', String(size));
        return protect(new Response(request.method === 'HEAD' ? null : data, {status: 200, headers}));
      }
    }
    return legacyWorker.fetch(request, env);
  }
};
